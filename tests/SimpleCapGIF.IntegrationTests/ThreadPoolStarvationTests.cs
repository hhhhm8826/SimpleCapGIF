using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Capture;
using SimpleCapGIF.Windows.Encoding;

namespace SimpleCapGIF.IntegrationTests;

public sealed class ThreadPoolStarvationTests
{
    [Fact]
    public void CaptureCompletesWhenOnlyTwoPoolWorkersAreFree()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            RunWithTwoFreePoolWorkers(() =>
            {
                using var frames = new CountdownEvent(3);
                var capture = new DxgiCaptureSession(FfmpegToolchain.Resolve(), new StaticSource(), new NoCursor(), new FrameCounter(frames));
                capture.StartAsync(Request(directory), CancellationToken.None).GetAwaiter().GetResult();
                Assert.True(frames.Wait(TimeSpan.FromSeconds(5)));
                var recorded = capture.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
                Assert.Equal(CaptureStopReason.Completed, recorded.StopReason);
                capture.DisposeAsync().AsTask().GetAwaiter().GetResult();
            });
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task HungFfmpegIsTerminatedWhenStartIsCanceled()
    {
        var directory = CreateTemporaryDirectory();
        var tools = FfmpegToolchain.Resolve();
        using var source = new StaticSource { SuspendExecutable = tools.FfmpegPath };
        try
        {
            await using var capture = new DxgiCaptureSession(tools, source, new NoCursor());
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            var starting = capture.StartAsync(Request(directory), cancellation.Token);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => starting.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.NotNull(source.Suspended);
            Assert.True(source.Suspended.HasExited);
        }
        finally
        {
            if (source.Suspended is { HasExited: false } process) process.Kill();
            source.Suspended?.Dispose();
            Directory.Delete(directory, recursive: true);
        }
    }

    // 160x90 BGRA exceeds the pipe buffer, so a write cannot finish until FFmpeg reads it.
    private static CaptureRequest Request(string directory) =>
        new(new PixelRect(0, 0, 160, 90), new PixelSize(160, 90), 10, directory, false);

    private static string CreateTemporaryDirectory() =>
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "SimpleCapGIF-pool-" + Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>Reproduces a PC with few cores on any machine: two blocked pipe readers would use up the pool.</summary>
    private static void RunWithTwoFreePoolWorkers(Action action)
    {
        const int freeWorkers = 2;
        ThreadPool.GetMinThreads(out var minimum, out var minimumIo);
        ThreadPool.GetMaxThreads(out var maximum, out var maximumIo);
        ThreadPool.GetAvailableThreads(out var available, out _);
        var limit = Math.Max(minimum, maximum - available + freeWorkers);
        using var release = new ManualResetEventSlim(false);
        using var started = new SemaphoreSlim(0);
        var blockers = new List<Task>();
        Exception? failure = null;
        var body = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { failure = exception; }
        }) { IsBackground = true };
        var completed = false;
        try
        {
            Assert.True(ThreadPool.SetMaxThreads(limit, maximumIo));
            Assert.True(ThreadPool.SetMinThreads(limit, minimumIo));
            while (true)
            {
                ThreadPool.GetAvailableThreads(out available, out _);
                if (available <= freeWorkers) break;
                blockers.Add(Task.Run(() => { started.Release(); release.Wait(); }));
                Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
            }

            body.Start();
            completed = body.Join(TimeSpan.FromSeconds(20));
        }
        finally
        {
            release.Set();
            ThreadPool.SetMaxThreads(maximum, maximumIo);
            ThreadPool.SetMinThreads(minimum, minimumIo);
            foreach (var blocker in blockers) ((IAsyncResult)blocker).AsyncWaitHandle.WaitOne();
            // With workers available again, a starved body can unwind before its directory is deleted.
            if (body.IsAlive) body.Join(TimeSpan.FromSeconds(20));
        }

        Assert.True(failure is null, failure?.ToString());
        Assert.True(completed, "The operation stalled while two pool workers were free.");
    }

    private sealed class NoCursor : ICursorFrameCompositor
    {
        public void Composite(byte[] target, PixelSize targetSize, PixelRect sourceRegion) { }
    }

    private sealed class FrameCounter(CountdownEvent frames) : ICaptureFrameObserver
    {
        public void OnFrame(ReadOnlySpan<byte> frame, PixelSize size, TimeSpan elapsed)
        {
            if (!frames.IsSet) frames.Signal();
        }
    }

    private sealed class StaticSource : ICaptureFrameSource, ICaptureFrameSourceFactory
    {
        internal string? SuspendExecutable { get; init; }
        internal Process? Suspended { get; private set; }

        // The session starts FFmpeg before it creates the frame source.
        public ICaptureFrameSource Create(PixelRect region, PixelSize outputSize)
        {
            if (SuspendExecutable is null) return this;
            foreach (var process in Process.GetProcessesByName("ffmpeg"))
            {
                if (Suspended is null && IsTarget(process))
                {
                    Suspended = process;
                    Assert.Equal(0, NtSuspendProcess(process.Handle));
                }
                else process.Dispose();
            }

            return this;
        }

        private bool IsTarget(Process process)
        {
            try { return string.Equals(process.MainModule?.FileName, SuspendExecutable, StringComparison.OrdinalIgnoreCase); }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
        }

        public bool TryAcquireLatest(uint timeoutMilliseconds) => true;
        public void CopyCurrentFrame(Span<byte> destination) => destination.Fill(64);
        public void Dispose() { }
    }

    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(IntPtr process);
}
