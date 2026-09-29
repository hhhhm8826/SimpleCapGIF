using System.Globalization;
using System.Text.Json;
using SimpleCapGIF.Core.Models;

namespace SimpleCapGIF.Windows.Encoding;

public static class CaptureFileVerifier
{
    // Count decoded frames, not just container metadata. A broken/truncated intermediate is not recovery success.
    public static async Task VerifyAsync(FfmpegToolchain tools, RecordedSession session, CancellationToken cancellationToken)
    {
        await tools.VerifyAsync(cancellationToken).ConfigureAwait(false);
        using var process = FfmpegProcess.Start(tools.FfprobePath,
            ["-v", "error", "-select_streams", "v:0", "-count_frames", "-show_entries",
             "stream=codec_name,width,height,nb_read_frames:format=format_name", "-of", "json", session.TemporaryVideoPath], false);
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        var exitCode = await FfmpegProcess.WaitForExitAsync(process, cancellationToken).ConfigureAwait(false);
        var output = await outputTask.ConfigureAwait(false);
        var error = await errorTask.ConfigureAwait(false);
        if (exitCode != 0 || !string.IsNullOrWhiteSpace(error)) throw new InvalidDataException("Capture verification failed: " + error);
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var streams = root.GetProperty("streams");
        if (streams.GetArrayLength() != 1) throw new InvalidDataException("Capture video stream is missing.");
        var stream = streams[0];
        if (stream.GetProperty("codec_name").GetString() != "ffv1" ||
            stream.GetProperty("width").GetInt32() != session.FrameSize.Width ||
            stream.GetProperty("height").GetInt32() != session.FrameSize.Height ||
            !long.TryParse(stream.GetProperty("nb_read_frames").GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var count) ||
            count != session.FrameCount || count <= 0 ||
            root.GetProperty("format").GetProperty("format_name").GetString()?.Contains("matroska", StringComparison.Ordinal) != true)
            throw new InvalidDataException("Capture format, dimensions or decoded frame count do not match the recorded session.");
    }
}
