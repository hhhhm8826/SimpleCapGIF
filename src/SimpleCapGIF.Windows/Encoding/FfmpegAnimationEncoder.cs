using System.Globalization;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Localization;
using SimpleCapGIF.Windows.Capture;

namespace SimpleCapGIF.Windows.Encoding;

public sealed class FfmpegAnimationEncoder(FfmpegToolchain toolchain, AnimationFormat format) : IAnimationEncoder
{
    public AnimationFormat Format { get; } = format;

    public async Task<EncodeResult> EncodeAsync(RecordedSession session, string destinationPath, IProgress<EncodeProgress>? progress, CancellationToken cancellationToken)
    {
        using var diagnostics = OperationDiagnostics.Begin("encode");
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        await toolchain.VerifyAsync(cancellationToken).ConfigureAwait(false);
        var directory = Path.GetDirectoryName(destinationPath) ?? throw new InvalidOperationException(AppStrings.InvalidSettingsFolder);
        Directory.CreateDirectory(directory);
        var driveRoot = Path.GetPathRoot(Path.GetFullPath(directory)) ?? throw new IOException(AppStrings.StorageDeviceUnavailable);
        if (new DriveInfo(driveRoot).AvailableFreeSpace < Math.Max(1_000_000L, session.FrameSize.Area * 4))
            throw new IOException(AppStrings.DiskSpaceLow);
        var extension = Path.GetExtension(destinationPath);
        var partialPath = Path.Combine(directory, Path.GetFileNameWithoutExtension(destinationPath) + ".partial" + extension);
        await DeleteFileWithRetryAsync(partialPath).ConfigureAwait(false);
        progress?.Report(new EncodeProgress(0, AppStrings.Converting));

        try
        {
            var encodeTiming = diagnostics?.Measure(CaptureStage.Encode);
            var arguments = CreateArguments(session, partialPath);
            using var process = FfmpegProcess.Start(toolchain.FfmpegPath, arguments, redirectInput: false);
            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            var exitCode = await FfmpegProcess.WaitForExitAsync(process, cancellationToken).ConfigureAwait(false);
            _ = await outputTask.ConfigureAwait(false);
            var error = await errorTask.ConfigureAwait(false);
            if (exitCode != 0 || !File.Exists(partialPath))
            {
                throw new InvalidOperationException(AppStrings.Format(AppStrings.AnimationSaveFailedFormat, DisplayName, error));
            }

            encodeTiming?.Dispose();
            using var verificationTiming = diagnostics?.Measure(CaptureStage.Verification);
            progress?.Report(new EncodeProgress(0.9, AppStrings.Verifying));
            if (Format == AnimationFormat.WebP)
            {
                await AnimatedWebPNormalizer.EnsureAnimatedAsync(partialPath, session, cancellationToken).ConfigureAwait(false);
            }
            await AnimationFileVerifier.VerifyAsync(toolchain, Format, partialPath, session, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (File.Exists(destinationPath)) throw new IOException(AppStrings.DestinationExists);
            File.Move(partialPath, destinationPath);
            var bytes = new FileInfo(destinationPath).Length;
            progress?.Report(new EncodeProgress(1, AppStrings.Saved));
            return new EncodeResult(destinationPath, bytes, session.Duration, session.FrameCount);
        }
        catch
        {
            await DeleteFileWithRetryAsync(partialPath).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task DeleteFileWithRetryAsync(string path)
    {
        const int maximumAttempts = 5;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Delete(path);
                return;
            }
            catch (IOException) when (attempt < maximumAttempts)
            {
            }
            catch (UnauthorizedAccessException) when (attempt < maximumAttempts)
            {
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), CancellationToken.None).ConfigureAwait(false);
        }
    }

    private string DisplayName => Format == AnimationFormat.Gif ? "GIF" : "WebP";

    private string[] CreateArguments(RecordedSession session, string outputPath)
    {
        var timingFilter = CreateTimingFilter(session);
        return Format switch
        {
            AnimationFormat.Gif =>
            [
                "-hide_banner", "-loglevel", "warning", "-i", session.TemporaryVideoPath,
                "-filter_complex", $"[0:v]{timingFilter},split[a][b];[a]palettegen=max_colors=192:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle",
                "-loop", "0", "-final_delay", GifFinalDelay(session), "-fps_mode", "passthrough", "-y", outputPath,
            ],
            AnimationFormat.WebP =>
            [
                "-hide_banner", "-loglevel", "warning", "-i", session.TemporaryVideoPath,
                "-vf", timingFilter,
                "-an", "-c:v", "libwebp_anim", "-lossless", "0", "-quality", "75", "-compression_level", "4", "-loop", "0", "-fps_mode", "passthrough", "-y", outputPath,
            ],
            _ => throw new InvalidOperationException(AppStrings.UnsupportedFormat),
        };
    }

    internal static string CreateTimingFilter(RecordedSession session)
    {
        if (session.UsesTimeGrid) return "settb=AVTB,setpts=PTS";
        var nominalDurationSeconds = session.FrameCount / (double)session.FramesPerSecond;
        if (nominalDurationSeconds <= 0 || session.Duration <= TimeSpan.Zero) return "settb=AVTB,setpts=PTS";
        var scale = session.Duration.TotalSeconds / nominalDurationSeconds;
        return $"settb=AVTB,setpts={scale.ToString("0.########", CultureInfo.InvariantCulture)}*PTS";
    }

    private static string GifFinalDelay(RecordedSession session)
    {
        if (!session.UsesTimeGrid) return "-1";
        // GIF timestamps are centiseconds. Keep prior event PTS intact and trim only
        // the tail to stop; delays below 2 cs are commonly interpreted as 100 ms.
        var lastTimestamp = Math.Round((session.FrameCount - 1) * 100d / session.FramesPerSecond, MidpointRounding.AwayFromZero);
        var end = Math.Round(session.Duration.TotalSeconds * 100, MidpointRounding.AwayFromZero);
        return Math.Clamp(end - lastTimestamp, 2, ushort.MaxValue).ToString(CultureInfo.InvariantCulture);
    }
}
