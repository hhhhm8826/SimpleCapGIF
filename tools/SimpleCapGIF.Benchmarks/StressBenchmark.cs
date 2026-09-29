using System.Diagnostics;
using System.IO;
using System.Text.Json;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Capture;
using SimpleCapGIF.Windows.Encoding;
using SimpleCapGIF.Windows.Storage;

internal static class StressBenchmark
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    internal static async Task RunAsync(string output, bool highOnly = false)
    {
        if (Directory.Exists(output)) throw new IOException("Use a fresh evidence directory.");
        Directory.CreateDirectory(output);
        var tools = FfmpegToolchain.Resolve();
        await tools.VerifyAsync();
        var previous = Environment.GetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT");
        Environment.SetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT", Path.Combine(output, "diagnostics"));
        var storage = new SessionStorage(Path.Combine(output, "storage"));
        var rows = new List<object>();
        using var app = Process.GetCurrentProcess();
        try
        {
            for (var iteration = highOnly ? 20 : 0; iteration < 21; iteration++)
            {
                var high = iteration == 20;
                var size = high ? new PixelSize(1280, 720) : new PixelSize(800, 450);
                var fps = high ? 30 : 15;
                var seconds = high ? 30 : 1;
                var folder = storage.CreateSessionDirectory();
                var format = iteration % 2 == 0 ? AnimationFormat.Gif : AnimationFormat.WebP;
                long temporaryBytes;
                long frames;
                double duration;
                var outputs = new List<object>();
                // Diagnostic watchdog, not an application slow-encode failure policy.
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(15));
                using (storage.AcquireSessionLease(folder))
                {
                    await using (var sampler = new FfmpegSampleEstimator(tools, format, Path.Combine(folder, "estimate"), _ => { }))
                    await using (var capture = new DxgiCaptureSession(tools, new SourceFactory(), new NoCursor(), sampler))
                    {
                        await capture.StartAsync(new CaptureRequest(new PixelRect(0, 0, size.Width, size.Height), size, fps, folder), timeout.Token);
                        await Task.Delay(TimeSpan.FromSeconds(seconds), timeout.Token);
                        var session = await capture.StopAsync(timeout.Token);
                        await File.WriteAllTextAsync(Path.Combine(output, $"session-{iteration}.json"), JsonSerializer.Serialize(session, JsonOptions));
                        if (session.StopReason != CaptureStopReason.Completed) throw new InvalidDataException("Synthetic stress capture interrupted.");
                        frames = session.FrameCount;
                        duration = session.Duration.TotalSeconds;
                        temporaryBytes = new FileInfo(session.TemporaryVideoPath).Length;
                        foreach (var target in high ? new[] { AnimationFormat.WebP, AnimationFormat.Gif } : new[] { format })
                        {
                            var name = $"run-{iteration}-{target}.{(target == AnimationFormat.Gif ? "gif" : "webp")}";
                            var clock = Stopwatch.StartNew();
                            var result = await new FfmpegAnimationEncoder(tools, target).EncodeAsync(session, Path.Combine(output, name), null, timeout.Token);
                            outputs.Add(new { format = target.ToString(), result.Bytes, encodeAndVerifyMs = clock.Elapsed.TotalMilliseconds });
                        }
                    }
                }
                storage.CleanupSession(folder);
                if (Directory.Exists(folder)) throw new IOException("Session was not cleaned up.");
                app.Refresh();
                var activeChildren = FindRuntimeProcesses(tools.Root);
                if (activeChildren.Length != 0) throw new IOException("Runtime child remains after disposal: " + string.Join(',', activeChildren));
                rows.Add(new { iteration, high, width = size.Width, height = size.Height, fps, requestedSeconds = seconds, frames, duration,
                    temporaryBytes, remainingSessionDirectory = Directory.Exists(folder), activeChildren,
                    appPrivateBytes = app.PrivateMemorySize64, appRssBytes = app.WorkingSet64, appHandles = app.HandleCount,
                    managedBytes = GC.GetTotalMemory(false), outputs });
                await File.WriteAllTextAsync(Path.Combine(output, "results.json"), JsonSerializer.Serialize(new
                {
                    scope = "Synthetic capture source; real minimal FFV1/estimation/encoding/verification; no GPU or game",
                    runtime = tools.Root, ffmpegSha256 = FfmpegToolchain.FfmpegSha256, ffprobeSha256 = FfmpegToolchain.FfprobeSha256,
                    resourceSamplingMs = 100, highOnly, diagnosticTimeoutMinutes = 15, rows,
                }, JsonOptions));
                Console.WriteLine($"Stress {iteration}: {frames} frames, {duration:F3}s, temp {temporaryBytes} bytes, handles {app.HandleCount}; cleanup verified");
            }
        }
        catch (Exception error)
        {
            await File.WriteAllTextAsync(Path.Combine(output, "failure.json"), JsonSerializer.Serialize(new { type = error.GetType().FullName, error.Message, completedRuns = rows.Count }));
            throw;
        }
        finally { Environment.SetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT", previous); }
    }

    private static int[] FindRuntimeProcesses(string runtime)
    {
        var ids = new List<int>();
        foreach (var name in new[] { "ffmpeg", "ffprobe" })
        foreach (var process in Process.GetProcessesByName(name))
        {
            using (process)
            {
                try
                {
                    if (Path.GetDirectoryName(process.MainModule?.FileName)?.Equals(runtime, StringComparison.OrdinalIgnoreCase) == true) ids.Add(process.Id);
                }
                catch (InvalidOperationException) when (process.HasExited) { }
            }
        }
        return ids.ToArray();
    }

    private sealed class SourceFactory : ICaptureFrameSourceFactory
    {
        public ICaptureFrameSource Create(PixelRect region, PixelSize outputSize) => new Source(outputSize);
    }
    private sealed class Source(PixelSize size) : ICaptureFrameSource
    {
        private int _frame;
        public bool TryAcquireLatest(uint timeoutMilliseconds) => true;
        public void CopyCurrentFrame(Span<byte> destination)
        {
            var frame = _frame++;
            for (var y = 0; y < size.Height; y++)
            for (var x = 0; x < size.Width; x++)
            {
                var offset = (y * size.Width + x) * 4;
                destination[offset] = (byte)((x + frame * 11) ^ (y * 3));
                destination[offset + 1] = (byte)(y + frame * 7);
                destination[offset + 2] = (byte)(x / 3 + frame * 19);
                destination[offset + 3] = 255;
            }
        }
        public void Dispose() { }
    }
    private sealed class NoCursor : ICursorFrameCompositor
    {
        public void Composite(byte[] target, PixelSize targetSize, PixelRect sourceRegion) { }
    }
}
