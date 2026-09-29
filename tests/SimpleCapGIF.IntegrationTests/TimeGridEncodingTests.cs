using System.IO;
using System.Globalization;
using System.Text.Json;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;
using SimpleCapGIF.Windows.Encoding;

namespace SimpleCapGIF.IntegrationTests;

public sealed class TimeGridEncodingTests
{
    [Fact]
    public async Task IrregularEventsKeepTheirIntermediateTimeSlotsInEncodedGif()
    {
        var toolchain = FfmpegToolchain.Resolve();
        await toolchain.VerifyAsync();
        var directory = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-grid-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            int[] acquisitions = [0, 100, 350, 400, 720, 800, 900];
            var ids = new List<byte>();
            foreach (var milliseconds in acquisitions)
            {
                var repeats = CaptureTimeGrid.RepeatsBeforeCurrent(TimeSpan.FromMilliseconds(milliseconds), ids.Count, 10);
                for (var repeat = 0; repeat < repeats; repeat++) ids.Add(ids[^1]);
                ids.Add((byte)(20 + milliseconds / 10));
            }
            var intermediate = Path.Combine(directory, "capture.mkv");
            using (var writer = FfmpegProcess.Start(toolchain.FfmpegPath,
                ["-v", "error", "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", "32x32", "-framerate", "10", "-i", "pipe:0", "-c:v", "ffv1", "-level", "3", intermediate], true))
            {
                var error = writer.StandardError.ReadToEndAsync();
                var output = writer.StandardOutput.ReadToEndAsync();
                var frame = new byte[32 * 32 * 4];
                foreach (var id in ids)
                {
                    // Eight black/white bars encode the ID without relying on close palette colors.
                    for (var pixel = 0; pixel < frame.Length; pixel += 4)
                    {
                        var bit = (pixel / 4 % 32) / 4;
                        var value = (id & (1 << bit)) != 0 ? (byte)255 : (byte)0;
                        frame[pixel] = frame[pixel + 1] = frame[pixel + 2] = value;
                        frame[pixel + 3] = 255;
                    }
                    await writer.StandardInput.BaseStream.WriteAsync(frame);
                }
                writer.StandardInput.Close();
                Assert.Equal(0, await FfmpegProcess.WaitForExitAsync(writer, CancellationToken.None));
                Assert.Equal(string.Empty, await error);
                await output;
            }
            var session = new RecordedSession(intermediate, new PixelSize(32, 32), 10, TimeSpan.FromSeconds(1), ids.Count) { UsesTimeGrid = true };
            Assert.Equal("settb=AVTB,setpts=PTS", FfmpegAnimationEncoder.CreateTimingFilter(session with { Duration = TimeSpan.FromSeconds(0.95) }));
            var gif = Path.Combine(directory, "result.gif");
            await new FfmpegAnimationEncoder(toolchain, AnimationFormat.Gif).EncodeAsync(session, gif, null, CancellationToken.None);
            using var decoder = FfmpegProcess.Start(FixtureTools.FfmpegPath, ["-v", "error", "-i", gif, "-fps_mode", "passthrough", "-f", "rawvideo", "-pix_fmt", "bgra", "pipe:1"], false);
            var decoderError = decoder.StandardError.ReadToEndAsync();
            using var decoded = new MemoryStream();
            await decoder.StandardOutput.BaseStream.CopyToAsync(decoded);
            Assert.Equal(0, await FfmpegProcess.WaitForExitAsync(decoder, CancellationToken.None));
            Assert.Equal(string.Empty, await decoderError);
            var pixels = decoded.ToArray();
            Assert.Equal(ids.Count * 32 * 32 * 4, pixels.Length);
            var actual = new byte[ids.Count];
            for (var frame = 0; frame < ids.Count; frame++)
                for (var bit = 0; bit < 8; bit++)
                    if (pixels[frame * 32 * 32 * 4 + bit * 4 * 4 + 8] > 127) actual[frame] |= (byte)(1 << bit);
            Assert.Equal(ids, actual);
            using var probe = FfmpegProcess.Start(toolchain.FfprobePath,
                ["-v", "error", "-select_streams", "v:0", "-show_frames", "-show_entries", "frame=best_effort_timestamp_time", "-of", "json", gif], false);
            var probeOutput = probe.StandardOutput.ReadToEndAsync();
            var probeError = probe.StandardError.ReadToEndAsync();
            Assert.Equal(0, await FfmpegProcess.WaitForExitAsync(probe, CancellationToken.None));
            Assert.Equal(string.Empty, await probeError);
            using var timeline = JsonDocument.Parse(await probeOutput);
            var frames = timeline.RootElement.GetProperty("frames");
            Assert.Equal(ids.Count, frames.GetArrayLength());
            for (var index = 0; index < ids.Count; index++)
            {
                var timestamp = double.Parse(frames[index].GetProperty("best_effort_timestamp_time").GetString()!, CultureInfo.InvariantCulture);
                Assert.InRange(Math.Abs(timestamp - index / 10d), 0, 0.005);
            }
        }
        finally { Directory.Delete(directory, true); }
    }
}
