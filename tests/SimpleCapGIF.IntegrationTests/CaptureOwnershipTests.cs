using System.Collections.Concurrent;
using System.IO;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Capture;
using SimpleCapGIF.Windows.Encoding;

namespace SimpleCapGIF.IntegrationTests;

public sealed class CaptureOwnershipTests
{
    [Theory]
    [InlineData(CaptureStopReason.AcquisitionFailure)]
    [InlineData(CaptureStopReason.PerformanceLimit)]
    [InlineData(CaptureStopReason.StorageFailure)]
    public async Task SystemFailureFinalizesAndVerifiesExistingFrames(CaptureStopReason reason)
    {
        var directory = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-recovery-" + Guid.NewGuid().ToString("N"));
        using var source = new Source { Fault = new CaptureFailureException(reason, "Injected capture failure") };
        try
        {
            var tools = FfmpegToolchain.Resolve();
            await using var capture = new DxgiCaptureSession(tools, source, new NoCursor(), new Observer(source));
            await capture.StartAsync(new CaptureRequest(new PixelRect(0, 0, 32, 32), new PixelSize(32, 32), 10, directory, false), CancellationToken.None);
            await capture.Completion!.WaitAsync(TimeSpan.FromSeconds(15));
            var recorded = await capture.StopAsync(CancellationToken.None);
            Assert.Equal(reason, recorded.StopReason);
            Assert.Equal("Injected capture failure", recorded.InterruptionDetail);
            Assert.True(recorded.FrameCount > 0);
            Assert.Equal(recorded.FrameCount / 10d, recorded.Duration.TotalSeconds, 6);
            Assert.True(source.DisposedByOwner);
            await CaptureFileVerifier.VerifyAsync(tools, recorded, CancellationToken.None);
            var output = await new FfmpegAnimationEncoder(tools, AnimationFormat.Gif)
                .EncodeAsync(recorded, Path.Combine(directory, "partial-recovered.gif"), null, CancellationToken.None);
            Assert.True(output.Bytes > 0);
        }
        finally
        {
            source.Release.Set();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task CorruptIntermediateCannotPassRecoveryVerification()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "not a capture");
            var session = new RecordedSession(path, new PixelSize(32, 32), 10, TimeSpan.FromSeconds(1), 10);
            await Assert.ThrowsAsync<InvalidDataException>(() => CaptureFileVerifier.VerifyAsync(FfmpegToolchain.Resolve(), session, CancellationToken.None));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task CanceledStopWaitsForWorkerBeforeReleasingItsResources()
    {
        var directory = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-cancel-owner-" + Guid.NewGuid().ToString("N"));
        using var source = new Source();
        try
        {
            await using var capture = new DxgiCaptureSession(FfmpegToolchain.Resolve(), source, new NoCursor(), new Observer(source));
            await capture.StartAsync(new CaptureRequest(new PixelRect(0, 0, 32, 32), new PixelSize(32, 32), 10, directory, false), CancellationToken.None);
            Assert.True(source.Entered.Wait(TimeSpan.FromSeconds(5)));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            var stopping = capture.StopAsync(cancellation.Token);
            // A canceled caller cannot dispose the process/token underneath the blocked owner.
            Assert.False(stopping.IsCompleted);
            Assert.False(source.DisposedByOwner);
            source.Release.Set();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stopping.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.True(source.DisposedByOwner);
            Assert.Single(source.Threads.Distinct());
        }
        finally
        {
            source.Release.Set();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task OneDedicatedThreadOwnsSourceAndStopDiscardsInFlightNewScene()
    {
        var directory = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-owner-" + Guid.NewGuid().ToString("N"));
        using var source = new Source();
        var observer = new Observer(source);
        try
        {
            await using var capture = new DxgiCaptureSession(FfmpegToolchain.Resolve(), source, new NoCursor(), observer);
            await capture.StartAsync(new CaptureRequest(new PixelRect(0, 0, 32, 32), new PixelSize(32, 32), 10, directory, false), CancellationToken.None);
            Assert.True(source.Entered.Wait(TimeSpan.FromSeconds(5)));
            var stopping = capture.StopAsync(CancellationToken.None);
            source.Release.Set();
            var recorded = await stopping.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(recorded.UsesTimeGrid);
            Assert.All(observer.Values, value => Assert.Equal((byte)64, value));
            Assert.Single(source.Threads.Distinct());
            Assert.False(source.UsedPoolThread);
            Assert.True(source.DisposedByOwner);
            // Decode the actual lossless intermediate, including any stop-tail repeats.
            using var decoder = FfmpegProcess.Start(FfmpegToolchain.Resolve().FfmpegPath,
                ["-v", "error", "-i", recorded.TemporaryVideoPath, "-f", "rawvideo", "-pix_fmt", "bgra", "pipe:1"], false);
            var error = decoder.StandardError.ReadToEndAsync();
            using var pixels = new MemoryStream();
            await decoder.StandardOutput.BaseStream.CopyToAsync(pixels);
            Assert.Equal(0, await FfmpegProcess.WaitForExitAsync(decoder, CancellationToken.None));
            Assert.Equal(string.Empty, await error);
            var data = pixels.ToArray();
            Assert.Equal(recorded.FrameCount * 32 * 32 * 4, data.LongLength);
            for (var pixel = 0; pixel < data.Length; pixel += 4) Assert.Equal((byte)64, data[pixel]);
        }
        finally
        {
            source.Release.Set();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private sealed class NoCursor : ICursorFrameCompositor
    {
        public void Composite(byte[] target, PixelSize targetSize, PixelRect sourceRegion) { }
    }

    private sealed class Observer(Source source) : ICaptureFrameObserver
    {
        internal List<byte> Values { get; } = [];
        public void OnFrame(ReadOnlySpan<byte> frame, PixelSize size, TimeSpan elapsed)
        {
            Values.Add(frame[0]);
            source.Armed = true;
        }
    }

    private sealed class Source : ICaptureFrameSource, ICaptureFrameSourceFactory
    {
        internal ManualResetEventSlim Entered { get; } = new(false);
        internal ManualResetEventSlim Release { get; } = new(false);
        internal ConcurrentBag<int> Threads { get; } = [];
        internal bool Armed;
        internal bool UsedPoolThread;
        internal bool DisposedByOwner;
        internal Exception? Fault;
        private byte _value = 64;
        private void Track()
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            UsedPoolThread |= Thread.CurrentThread.IsThreadPoolThread;
        }
        public ICaptureFrameSource Create(PixelRect region, PixelSize outputSize) { Track(); return this; }
        public bool TryAcquireLatest(uint timeoutMilliseconds)
        {
            Track();
            if (Armed)
            {
                if (Fault is not null) throw Fault;
                Entered.Set();
                if (!Release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
                _value = 200;
            }
            return true;
        }
        public void CopyCurrentFrame(Span<byte> destination) { Track(); destination.Fill(_value); }
        public void Dispose()
        {
            if (!DisposedByOwner) { Track(); DisposedByOwner = true; }
            else { Entered.Dispose(); Release.Dispose(); }
        }
    }
}
