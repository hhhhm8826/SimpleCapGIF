using System.Security.Cryptography;
using SimpleCapGIF.Localization;

namespace SimpleCapGIF.Windows.Encoding;

public sealed class FfmpegToolchain
{
    private static readonly RuntimeManifest Manifest = LoadManifest("SimpleCapGIF.FfmpegManifest.json");
    public static string Version => Manifest.Version;
    public static string ArchiveSha256 => Manifest.Archive;
    public static string FfmpegSha256 => Manifest.Ffmpeg;
    public static string FfprobeSha256 => Manifest.Ffprobe;

    private static RuntimeManifest LoadManifest(string resource)
    {
        using var stream = typeof(FfmpegToolchain).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException("Missing embedded FFmpeg trust manifest.");
        using var document = System.Text.Json.JsonDocument.Parse(stream);
        var root = document.RootElement;
        return new RuntimeManifest(root.GetProperty("ffmpegSourceVersion").GetString()!,
            root.GetProperty("artifact").GetProperty("sha256").GetString()!,
            root.GetProperty("outputs").GetProperty("ffmpeg.exe").GetProperty("sha256").GetString()!,
            root.GetProperty("outputs").GetProperty("ffprobe.exe").GetProperty("sha256").GetString()!);
    }

    private sealed record RuntimeManifest(string Version, string Archive, string Ffmpeg, string Ffprobe);
    private readonly object _verificationSync = new();
    private Task? _verificationTask;
    private volatile bool _verified;
    private readonly RuntimeManifest _trust;

    private FfmpegToolchain(string root, RuntimeManifest? trust = null)
    {
        _trust = trust ?? Manifest;
        Root = root;
        FfmpegPath = Path.Combine(root, "ffmpeg.exe");
        FfprobePath = Path.Combine(root, "ffprobe.exe");
    }

    public string Root { get; }
    public string FfmpegPath { get; }
    public string FfprobePath { get; }

    // Only friend benchmark/test assemblies can request the fixed reference. App Resolve
    // never calls this path, even when packaged tools are missing or modified.
    internal static FfmpegToolchain ResolveReferenceForComparison(string root) =>
        new(root, LoadManifest("SimpleCapGIF.FfmpegReference.json"));

    public static FfmpegToolchain Resolve(string? explicitRoot = null)
    {
        if (explicitRoot is not null)
        {
            var explicitToolchain = new FfmpegToolchain(explicitRoot);
            if (File.Exists(explicitToolchain.FfmpegPath) && File.Exists(explicitToolchain.FfprobePath)) return explicitToolchain;
            throw new FileNotFoundException(AppStrings.FfmpegMissing);
        }

        // Packaged and development app outputs use the same location. Missing files must
        // never cause a search of CWD, PATH, environment overrides or repository caches.
        return Resolve(Path.Combine(AppContext.BaseDirectory, "resources", "ffmpeg"));
    }
    public async Task VerifyAsync(CancellationToken cancellationToken = default)
    {
        if (_verified) return;
        Task verificationTask;
        lock (_verificationSync)
        {
            verificationTask = _verificationTask ??= VerifyCoreAsync();
        }
        await verificationTask.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task VerifyCoreAsync()
    {
        var ffmpegHash = await ComputeSha256Async(FfmpegPath, CancellationToken.None).ConfigureAwait(false);
        var ffprobeHash = await ComputeSha256Async(FfprobePath, CancellationToken.None).ConfigureAwait(false);
        if (!ffmpegHash.Equals(_trust.Ffmpeg, StringComparison.OrdinalIgnoreCase) ||
            !ffprobeHash.Equals(_trust.Ffprobe, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(AppStrings.FfmpegChecksumMismatch);
        }

        _verified = true;
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }
}
