using SimpleCapGIF.Localization;
using System.Diagnostics;
using System.Text.Json;
using SimpleCapGIF.Core.Models;

namespace SimpleCapGIF.Windows.Storage;

public sealed class SessionStorage(string localAppDataRoot)
{
    public const long MaximumRecoveryBytes = 16L * 1024 * 1024 * 1024;
    public const int MaximumRecoverySessions = 3;
    public static readonly TimeSpan RecoveryLifetime = TimeSpan.FromHours(24);
    public sealed record RecoveryRecord(RecordedSession Session, AnimationFormat Format, DateTimeOffset ExpiresAt, string Failure);
    public static SessionStorage CreateDefault() => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimpleCapGIF"));

    public string SettingsPath => Path.Combine(localAppDataRoot, "settings.json");

    public string CreateSessionDirectory()
    {
        var path = Path.Combine(localAppDataRoot, "Temp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    public FileStream AcquireSessionLease(string sessionDirectory)
    {
        var resolved = ValidateSessionPath(sessionDirectory);
        // Deny other readers/writers across processes, but allow the lease owner to delete on Windows.
        return new FileStream(Path.Combine(resolved, "active.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.Delete);
    }

    public void CleanupSession(string sessionDirectory)
    {
        if (!Directory.Exists(sessionDirectory)) return;
        var resolved = ValidateSessionPath(sessionDirectory);
        using var lease = AcquireSessionLease(resolved);
        var pending = new Stack<string>();
        pending.Push(resolved);
        while (pending.TryPop(out var directory))
        {
            foreach (var child in Directory.EnumerateFileSystemEntries(directory))
            {
                var attributes = File.GetAttributes(child);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException(AppStrings.UnexpectedSessionPath);
                if ((attributes & FileAttributes.Directory) != 0) pending.Push(child);
            }
        }
        Directory.Delete(resolved, recursive: true);
    }

    public void PreserveRecovery(RecordedSession session, AnimationFormat format, string failure, DateTimeOffset now)
    {
        var directory = ValidateSessionPath(Path.GetDirectoryName(session.TemporaryVideoPath)!);
        if (GetSessionBytes(directory) > MaximumRecoveryBytes) throw new IOException("Recovery session exceeds the 16 GiB retention limit.");
        var record = new RecoveryRecord(session, format, now + RecoveryLifetime, failure);
        var path = Path.Combine(directory, "recovery.json");
        File.WriteAllText(path, JsonSerializer.Serialize(record));
    }

    private static long GetSessionBytes(string directory)
    {
        long bytes = 0;
        var pending = new Stack<string>();
        pending.Push(directory);
        while (pending.TryPop(out var current))
        {
            foreach (var child in Directory.EnumerateFileSystemEntries(current))
            {
                var attributes = File.GetAttributes(child);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException(AppStrings.UnexpectedSessionPath);
                if ((attributes & FileAttributes.Directory) != 0) pending.Push(child);
                else bytes = checked(bytes + new FileInfo(child).Length);
            }
        }
        return bytes;
    }

    private string ValidateSessionPath(string sessionDirectory)
    {
        var expectedRoot = Path.GetFullPath(Path.Combine(localAppDataRoot, "Temp"));
        var resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sessionDirectory));
        if (!string.Equals(Path.GetDirectoryName(resolved), expectedRoot, StringComparison.OrdinalIgnoreCase) ||
            (File.GetAttributes(resolved) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException(AppStrings.UnexpectedSessionPath);
        return resolved;
    }

    public void CleanupOrphans(DateTimeOffset now)
        => CleanupOrphans(now, MaximumRecoveryBytes, MaximumRecoverySessions);

    internal void CleanupOrphans(DateTimeOffset now, long maximumBytes, int maximumSessions)
    {
        var root = Path.Combine(localAppDataRoot, "Temp");
        if (!Directory.Exists(root)) return;
        var recoveries = new List<(string Path, DateTimeOffset ExpiresAt, long Bytes)>();
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            try
            {
                var expired = now - Directory.GetLastWriteTimeUtc(directory) > RecoveryLifetime;
                using (AcquireSessionLease(directory))
                {
                    var metadata = Path.Combine(directory, "recovery.json");
                    if (File.Exists(metadata))
                    {
                        RecoveryRecord? record = null;
                        try { record = JsonSerializer.Deserialize<RecoveryRecord>(File.ReadAllText(metadata)); }
                        catch (JsonException exception) { Trace.TraceError("Invalid recovery metadata in {0}: {1}", directory, exception); }
                        if (record is not null)
                        {
                            expired = now >= record.ExpiresAt;
                            if (!expired) recoveries.Add((directory, record.ExpiresAt, GetSessionBytes(directory)));
                        }
                    }
                }
                if (expired) CleanupSession(directory);
            }
            catch (IOException) { } // Active lease or a concurrently removed orphan.
            catch (UnauthorizedAccessException) { }
            catch (InvalidOperationException exception) { Trace.TraceError("Unsafe session cleanup refused: {0}", exception); }
        }
        long retainedBytes = 0;
        var retainedCount = 0;
        foreach (var recovery in recoveries.OrderByDescending(static item => item.ExpiresAt))
        {
            if (retainedCount < maximumSessions && recovery.Bytes <= maximumBytes - retainedBytes)
            {
                retainedBytes += recovery.Bytes;
                retainedCount++;
                continue;
            }
            try
            {
                Trace.TraceWarning("Recovery retention limit: removing inactive session {0}", recovery.Path);
                CleanupSession(recovery.Path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
