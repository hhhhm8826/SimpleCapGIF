using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using System.Collections.Concurrent;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Localization;

namespace SimpleCapGIF.Core.Services;

public interface ISettingsStore
{
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

public sealed class JsonSettingsStore(string path) : ISettingsStore
{
    private sealed class WriteQueue
    {
        internal readonly object Sync = new();
        internal Task Tail = Task.CompletedTask;
    }

    private static readonly ConcurrentDictionary<string, WriteQueue> Queues = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] PlacementFields =
        ["MonitorX", "MonitorY", "MonitorWidth", "MonitorHeight", "OffsetX", "OffsetY", "Width", "Height"];
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            await using var stream = File.OpenRead(path);
            var root = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (root is not JsonObject document) return new AppSettings();
            if (document.TryGetPropertyValue("SchemaVersion", out var schema) &&
                (schema is not JsonValue value || !value.TryGetValue<int>(out var version) || version != 1))
            {
                document.Remove("SchemaVersion");
                document.Remove("LastCustomRegion");
            }
            if (document["LastCustomRegion"] is JsonObject placementNode &&
                PlacementFields.Any(field => !placementNode.ContainsKey(field)))
                document.Remove("LastCustomRegion");
            // Bad placement numbers must not discard valid recording preferences or calibration.
            try
            {
                var placement = document["LastCustomRegion"]?.Deserialize<RegionPlacement>(SerializerOptions);
                if (placement is not null && !RegionRestoreService.IsValid(placement))
                    ResetPlacement(document);
            }
            catch (JsonException) { ResetPlacement(document); }

            try
            {
                if (document.TryGetPropertyValue("LastCustomRegionSize", out var sizeNode) && sizeNode is null)
                    document.Remove("LastCustomRegionSize");
                var size = document["LastCustomRegionSize"]?.Deserialize<SimpleCapGIF.Core.Geometry.PixelSize>(SerializerOptions);
                if (size is { } legacySize && (legacySize.Width < SelectionRegionService.MinimumWidth || legacySize.Height < SelectionRegionService.MinimumHeight))
                    document.Remove("LastCustomRegionSize");
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or OverflowException)
            {
                document.Remove("LastCustomRegionSize");
            }

            return document.Deserialize<AppSettings>(SerializerOptions) ?? new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
        catch (IOException)
        {
            return new AppSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    private static void ResetPlacement(JsonObject document)
    {
        document.Remove("LastCustomRegion");
        document.Remove("LastCustomRegionSize");
    }

    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var queue = Queues.GetOrAdd(Path.GetFullPath(path), static _ => new WriteQueue());
        lock (queue.Sync)
        {
            var snapshot = JsonSerializer.SerializeToUtf8Bytes(settings, SerializerOptions);
            var previous = queue.Tail;
            queue.Tail = WriteAfterAsync(previous, snapshot, cancellationToken);
            return queue.Tail;
        }
    }

    private async Task WriteAfterAsync(Task previous, byte[] snapshot, CancellationToken cancellationToken)
    {
        // Do not run file I/O while holding the queue lock.
        await Task.Yield();
        try { await previous.ConfigureAwait(false); }
        catch (Exception) { /* A failed request must not poison subsequent saves. */ }
        cancellationToken.ThrowIfCancellationRequested();

        var directory = Path.GetDirectoryName(path) ?? throw new InvalidOperationException(AppStrings.InvalidSettingsFolder);
        Directory.CreateDirectory(directory);
        var temporaryPath = path + $".{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
            {
                await stream.WriteAsync(snapshot, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(temporaryPath); }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }
}
