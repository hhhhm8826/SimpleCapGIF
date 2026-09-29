using System.IO;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Encoding;

namespace SimpleCapGIF.IntegrationTests;

public sealed class StopTailEncodingTests
{
    [Theory]
    [InlineData(AnimationFormat.Gif, 5)]
    [InlineData(AnimationFormat.Gif, 10)]
    [InlineData(AnimationFormat.Gif, 15)]
    [InlineData(AnimationFormat.Gif, 20)]
    [InlineData(AnimationFormat.Gif, 30)]
    [InlineData(AnimationFormat.WebP, 5)]
    [InlineData(AnimationFormat.WebP, 10)]
    [InlineData(AnimationFormat.WebP, 15)]
    [InlineData(AnimationFormat.WebP, 20)]
    [InlineData(AnimationFormat.WebP, 30)]
    public async Task StopJustAfterGridBoundaryKeepsFinalDurationWithinOriginalTolerance(AnimationFormat format, int fps)
    {
        var root = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-stop-tail-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var tools = FfmpegToolchain.Resolve();
            await tools.VerifyAsync();
            var video = Path.Combine(root, "capture.mkv");
            using (var writer = FfmpegProcess.Start(tools.FfmpegPath,
                ["-v", "error", "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", "32x32", "-framerate", fps.ToString(System.Globalization.CultureInfo.InvariantCulture), "-i", "pipe:0", "-c:v", "ffv1", video], true))
            {
                var error = writer.StandardError.ReadToEndAsync();
                var stdout = writer.StandardOutput.ReadToEndAsync();
                var frame = new byte[32 * 32 * 4];
                for (var index = 0; index <= fps; index++)
                {
                    frame.AsSpan().Fill((byte)(index * 15));
                    for (var alpha = 3; alpha < frame.Length; alpha += 4) frame[alpha] = 255;
                    await writer.StandardInput.BaseStream.WriteAsync(frame);
                }
                writer.StandardInput.Close();
                Assert.Equal(0, await FfmpegProcess.WaitForExitAsync(writer, CancellationToken.None));
                Assert.Equal(string.Empty, await error);
                _ = await stdout;
            }
            var session = new RecordedSession(video, new PixelSize(32, 32), fps, TimeSpan.FromSeconds(1.00001), fps + 1) { UsesTimeGrid = true };
            var destination = Path.Combine(root, format == AnimationFormat.Gif ? "result.gif" : "result.webp");
            var result = await new FfmpegAnimationEncoder(tools, format).EncodeAsync(session, destination, null, CancellationToken.None);
            Assert.Equal(fps + 1, result.FrameCount);
            Assert.True(File.Exists(destination));
        }
        finally { Directory.Delete(root, true); }
    }
}
