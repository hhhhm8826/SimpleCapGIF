using System.Security.Cryptography;
using System.Text.Json;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;

namespace SimpleCapGIF.Windows.Encoding;

/// <summary>Explicit packaging diagnostic; does not access the screen or user settings.</summary>
public static class PackagedRuntimeSmoke
{
    public static async Task<int> RunAsync(string outputDirectory)
    {
        var output = Path.GetFullPath(outputDirectory);
        if (Directory.Exists(output)) return 2;
        Directory.CreateDirectory(output);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            var tools = FfmpegToolchain.Resolve();
            await tools.VerifyAsync(timeout.Token).ConfigureAwait(false);
            var video = Path.Combine(output, "capture.mkv");
            using (var process = FfmpegProcess.Start(tools.FfmpegPath,
                ["-v", "error", "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", "64x32", "-framerate", "10", "-i", "pipe:0", "-c:v", "ffv1", "-level", "3", video], true))
            {
                var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
                var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
                try
                {
                    var frame = new byte[64 * 32 * 4];
                    for (var index = 0; index < 10; index++)
                    {
                        for (var pixel = 0; pixel < frame.Length; pixel += 4)
                        {
                            frame[pixel] = (byte)(pixel / 4 + index * 13);
                            frame[pixel + 1] = (byte)(index * 25);
                            frame[pixel + 2] = (byte)(pixel / 256 * 8);
                            frame[pixel + 3] = 255;
                        }
                        await process.StandardInput.BaseStream.WriteAsync(frame, timeout.Token).ConfigureAwait(false);
                    }
                    process.StandardInput.Close();
                    var exit = await FfmpegProcess.WaitForExitAsync(process, timeout.Token).ConfigureAwait(false);
                    _ = await stdout.ConfigureAwait(false);
                    var error = await stderr.ConfigureAwait(false);
                    if (exit != 0 || error.Length != 0) throw new InvalidDataException("Smoke FFV1 failed: " + error);
                }
                finally { await FfmpegProcess.TerminateAsync(process).ConfigureAwait(false); }
            }
            var session = new RecordedSession(video, new PixelSize(64, 32), 10, TimeSpan.FromSeconds(1), 10) { UsesTimeGrid = true };
            await CaptureFileVerifier.VerifyAsync(tools, session, timeout.Token).ConfigureAwait(false);
            foreach (var format in new[] { AnimationFormat.Gif, AnimationFormat.WebP })
            {
                var destination = Path.Combine(output, format == AnimationFormat.Gif ? "result.gif" : "result.webp");
                await new FfmpegAnimationEncoder(tools, format).EncodeAsync(session, destination, null, timeout.Token).ConfigureAwait(false);
            }
            await File.WriteAllTextAsync(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
            {
                success = true,
                scope = "Packaged app synthetic FFV1/GIF/WebP conversion and production verification; no desktop capture",
                baseDirectory = AppContext.BaseDirectory,
                currentDirectory = Environment.CurrentDirectory,
                runtimeRoot = tools.Root,
                ffmpegSha256 = await HashAsync(tools.FfmpegPath).ConfigureAwait(false),
                ffprobeSha256 = await HashAsync(tools.FfprobePath).ConfigureAwait(false),
                manifestArchiveSha256 = FfmpegToolchain.ArchiveSha256,
            }), CancellationToken.None).ConfigureAwait(false);
            return 0;
        }
        catch (Exception error)
        {
            await File.WriteAllTextAsync(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
            {
                success = false, error = error.GetType().FullName, detail = error.Message,
                baseDirectory = AppContext.BaseDirectory, currentDirectory = Environment.CurrentDirectory,
            }), CancellationToken.None).ConfigureAwait(false);
            return 1;
        }
    }

    private static async Task<string> HashAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream).ConfigureAwait(false));
    }
}
