using System.Diagnostics;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;
using SimpleCapGIF.Localization;
using SimpleCapGIF.Windows.Encoding;

namespace SimpleCapGIF.Windows.Capture;

public sealed class DxgiCaptureSession : ICaptureSession
{
    private static readonly TimeSpan InitialFrameSettleTime = TimeSpan.FromMilliseconds(125);
    private readonly FfmpegToolchain _toolchain;
    private readonly ICaptureFrameObserver? _frameObserver;
    private readonly ICaptureFrameSourceFactory _frameSourceFactory;
    private readonly ICursorFrameCompositor _cursorCompositor;
    private readonly object _sync = new();
    private readonly ManualResetEventSlim _stopSignal = new(false);
    private CancellationTokenSource? _lifetimeCancellation;
    private Task<RecordedSession>? _captureTask;
    private Process? _process;
    private Stopwatch? _clock;
    private long _framesWritten;
    private long _bytesWritten;
    private long _backlogTicks;
    private long _actualFramesPerSecondBits;
    private int _performanceDegraded;
    private int _stopRequested;
    private long _startRequestedAt;
    private long _stopRequestedAt;
    private bool _disposed;

    public DxgiCaptureSession(FfmpegToolchain toolchain, ICaptureFrameObserver? frameObserver = null)
        : this(toolchain, new DxgiFrameSourceFactory(), new WindowsCursorFrameCompositor(), frameObserver)
    {
    }

    internal DxgiCaptureSession(
        FfmpegToolchain toolchain,
        ICaptureFrameSourceFactory frameSourceFactory,
        ICursorFrameCompositor cursorCompositor,
        ICaptureFrameObserver? frameObserver = null)
    {
        _toolchain = toolchain;
        _frameSourceFactory = frameSourceFactory;
        _cursorCompositor = cursorCompositor;
        _frameObserver = frameObserver;
    }

    public CaptureStatistics Statistics => new(
        _clock?.Elapsed ?? TimeSpan.Zero,
        Interlocked.Read(ref _framesWritten),
        Interlocked.Read(ref _bytesWritten),
        TimeSpan.FromTicks(Interlocked.Read(ref _backlogTicks)),
        BitConverter.Int64BitsToDouble(Interlocked.Read(ref _actualFramesPerSecondBits)),
        Volatile.Read(ref _performanceDegraded) != 0);

    public Task? Completion
    {
        get
        {
            lock (_sync) return _captureTask;
        }
    }

    public async Task StartAsync(CaptureRequest request, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        request = request with { FramesPerSecond = ValidateFps(request.FramesPerSecond) };
        lock (_sync)
        {
            if (_captureTask is not null) throw new InvalidOperationException(AppStrings.AlreadyRecording);
        }

        _startRequestedAt = Stopwatch.GetTimestamp();
        await _toolchain.VerifyAsync(cancellationToken).ConfigureAwait(false);
        Directory.CreateDirectory(request.SessionDirectory);
        EnsureDiskSpace(request.SessionDirectory, request.OutputSize.Area * 4 * request.FramesPerSecond * 10);
        var videoPath = Path.Combine(request.SessionDirectory, "capture.mkv");
        var arguments = new[]
        {
            "-hide_banner", "-loglevel", "warning",
            "-f", "rawvideo",
            "-pixel_format", "bgra",
            "-video_size", $"{request.OutputSize.Width}x{request.OutputSize.Height}",
            "-framerate", request.FramesPerSecond.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "-i", "pipe:0",
            "-an", "-c:v", "ffv1", "-level", "3", "-y", videoPath,
        };

        var process = FfmpegProcess.Start(_toolchain.FfmpegPath, arguments, redirectInput: true);
        var lifetimeCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var initialized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_sync)
        {
            _process = process;
            _lifetimeCancellation = lifetimeCancellation;
            _clock = Stopwatch.StartNew();
            _framesWritten = 0;
            _bytesWritten = 0;
            _backlogTicks = 0;
            _actualFramesPerSecondBits = BitConverter.DoubleToInt64Bits(request.FramesPerSecond);
            _performanceDegraded = 0;
            _stopSignal.Reset();
            _stopRequested = 0;
            _stopRequestedAt = 0;
            _captureTask = Task.Factory.StartNew(
                () => CaptureLoop(request, videoPath, process, initialized, lifetimeCancellation.Token),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }

        try
        {
            await initialized.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lifetimeCancellation.Cancel();
            // The worker owns pipe shutdown. Do not dispose its process or token while it is unwinding.
            try { await _captureTask!.ConfigureAwait(false); }
            catch (Exception) { }
            throw;
        }
    }

    public async Task<RecordedSession> StopAsync(CancellationToken cancellationToken)
    {
        Task<RecordedSession> captureTask;
        lock (_sync)
        {
            captureTask = _captureTask ?? throw new InvalidOperationException(AppStrings.NotRecording);
            Interlocked.CompareExchange(ref _stopRequestedAt, Stopwatch.GetTimestamp(), 0);
            Interlocked.Exchange(ref _stopRequested, 1);
            _stopSignal.Set();
        }

        try
        {
            return await captureTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _lifetimeCancellation?.Cancel();
            try { await captureTask.ConfigureAwait(false); }
            catch (Exception) { }
            throw;
        }
        finally
        {
            lock (_sync)
            {
                _captureTask = null;
                _process?.Dispose();
                _process = null;
                _lifetimeCancellation?.Dispose();
                _lifetimeCancellation = null;
                _clock?.Stop();
            }
        }
    }

    private RecordedSession CaptureLoop(CaptureRequest request, string videoPath, Process process, TaskCompletionSource initialized, CancellationToken cancellationToken)
    {
        using var diagnostics = OperationDiagnostics.Begin("capture");
        diagnostics?.Track(process, "ffv1");
        diagnostics?.ConfigureCapture(request.FramesPerSecond, request.OutputSize.Width, request.OutputSize.Height);
        var standardErrorTask = FfmpegProcess.ReadToEndOnDedicatedThread(process.StandardError);
        var standardOutputTask = FfmpegProcess.ReadToEndOnDedicatedThread(process.StandardOutput);
        var frame = new byte[checked(request.OutputSize.Width * request.OutputSize.Height * 4)];
        var consecutiveSlowWrites = 0;
        var performanceMonitor = new CapturePerformanceMonitor(request.FramesPerSecond);
        var waits = new[] { _stopSignal.WaitHandle, cancellationToken.WaitHandle };
        var captureStartedAt = 0L;
        var previousFrameAt = Stopwatch.GetTimestamp();
        long observedTicks = 0;
        var acquiredAt = Stopwatch.GetTimestamp();

        void WriteFrame(bool repeated = false)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var writeStart = Stopwatch.GetTimestamp();
            try { process.StandardInput.BaseStream.WriteAsync(frame, cancellationToken).AsTask().GetAwaiter().GetResult(); }
            catch (IOException exception) { throw new CaptureFailureException(CaptureStopReason.PipeFailure, exception.Message, exception); }
            var duration = Stopwatch.GetElapsedTime(writeStart);
            diagnostics?.Record(CaptureStage.PipeWrite, duration);
            diagnostics?.Written(frame.Length);
            diagnostics?.RecordedFrame(Interlocked.Read(ref _framesWritten), acquiredAt, writeStart, repeated);
            diagnostics?.Record(CaptureStage.FrameInterval, Stopwatch.GetElapsedTime(previousFrameAt));
            previousFrameAt = Stopwatch.GetTimestamp();
            Interlocked.Exchange(ref _backlogTicks, duration.Ticks);
            consecutiveSlowWrites = duration >= TimeSpan.FromMilliseconds(500) ? consecutiveSlowWrites + 1 : 0;
            Interlocked.Increment(ref _framesWritten);
            Interlocked.Add(ref _bytesWritten, frame.Length);
            if (consecutiveSlowWrites >= 2) throw new CaptureFailureException(CaptureStopReason.PerformanceLimit, AppStrings.PerformanceTooSlow);
        }

        try
        {
            // This synchronous LongRunning worker owns all source/context calls, including disposal.
            using var source = _frameSourceFactory.Create(request.Region, request.OutputSize);
            using (diagnostics?.Measure(CaptureStage.Initialization))
            {
                AcquireInitialFrame(source, frame, cancellationToken);
                SettleInitialFrame(source, frame, cancellationToken);
            }
            diagnostics?.Record(CaptureStage.StartToFirstFrame, Stopwatch.GetElapsedTime(_startRequestedAt));
            if (Volatile.Read(ref _stopRequested) != 0) throw new OperationCanceledException(cancellationToken);
            captureStartedAt = Stopwatch.GetTimestamp();
            _clock?.Restart();
            while (Volatile.Read(ref _stopRequested) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var written = Interlocked.Read(ref _framesWritten);
                var elapsed = Stopwatch.GetElapsedTime(captureStartedAt);
                var next = CaptureTimeGrid.FrameTime(written, request.FramesPerSecond);
                if (next > elapsed)
                {
                    WaitHandle.WaitAny(waits, (int)Math.Ceiling((next - elapsed).TotalMilliseconds));
                    cancellationToken.ThrowIfCancellationRequested();
                    if (Volatile.Read(ref _stopRequested) != 0) break;
                }

                elapsed = Stopwatch.GetElapsedTime(captureStartedAt);
                var repeats = CaptureTimeGrid.RepeatsBeforeCurrent(elapsed, written, request.FramesPerSecond);
                for (var index = 0; index < repeats; index++) { diagnostics?.Repeat(); WriteFrame(repeated: true); }
                if (Volatile.Read(ref _stopRequested) != 0) break;
                var fresh = written == 0 || source.TryAcquireLatest(1);
                var observedAt = Stopwatch.GetTimestamp();
                // An acquisition crossing Stop cannot introduce a post-stop scene.
                if (Volatile.Read(ref _stopRequested) != 0) break;
                elapsed = Stopwatch.GetElapsedTime(captureStartedAt);
                repeats = CaptureTimeGrid.RepeatsBeforeCurrent(elapsed, Interlocked.Read(ref _framesWritten), request.FramesPerSecond);
                for (var index = 0; index < repeats; index++) { diagnostics?.Repeat(); WriteFrame(repeated: true); }
                if (Volatile.Read(ref _stopRequested) != 0) break;
                if (fresh) acquiredAt = observedAt;
                diagnostics?.Frame(fresh);
                if (source.LastPresentTimestamp > 0) diagnostics?.Record(CaptureStage.FrameAge, Stopwatch.GetElapsedTime(source.LastPresentTimestamp));
                source.CopyCurrentFrame(frame);
                if (request.IncludeCursor && diagnostics?.DisableCursor != true)
                {
                    using var cursorTiming = diagnostics?.Measure(CaptureStage.Cursor);
                    if (!source.TryCompositeCursor(frame)) _cursorCompositor.Composite(frame, request.OutputSize, request.Region);
                }
                if (diagnostics?.DisableSamples != true)
                {
                    using var sampleTiming = diagnostics?.Measure(CaptureStage.Sample);
                    _frameObserver?.OnFrame(frame, request.OutputSize, elapsed);
                }
                WriteFrame();
                initialized.TrySetResult(); // At least the first valid frame has been submitted.
                observedTicks++;
                var performance = performanceMonitor.Observe(Stopwatch.GetElapsedTime(captureStartedAt), observedTicks);
                Interlocked.Exchange(ref _actualFramesPerSecondBits, BitConverter.DoubleToInt64Bits(performance.ActualFramesPerSecond));
                Volatile.Write(ref _performanceDegraded, performance.IsDegraded ? 1 : 0);
                if (performance.ShouldStop) throw new CaptureFailureException(CaptureStopReason.PerformanceLimit, AppStrings.PerformanceTooSlow);
                if (observedTicks % (request.FramesPerSecond * 2L) == 0)
                    EnsureDiskSpace(request.SessionDirectory, request.OutputSize.Area * 4 * request.FramesPerSecond * 5);
            }

            var stoppedAt = Interlocked.Read(ref _stopRequestedAt);
            var captureDuration = Stopwatch.GetElapsedTime(captureStartedAt, stoppedAt == 0 ? Stopwatch.GetTimestamp() : stoppedAt);
            var targetFrames = CaptureTimeGrid.FramesBeforeStop(captureDuration, request.FramesPerSecond);
            var missing = targetFrames - Interlocked.Read(ref _framesWritten);
            if (missing > Math.Max(1, request.FramesPerSecond / 2)) throw new CaptureFailureException(CaptureStopReason.PerformanceLimit, AppStrings.PerformanceTooSlow);
            for (var index = 0L; index < missing; index++) { diagnostics?.Repeat(); WriteFrame(repeated: true); }
            if (stoppedAt != 0) diagnostics?.Record(CaptureStage.StopToSupplyEnd, Stopwatch.GetElapsedTime(stoppedAt));
            using var finalizationTiming = diagnostics?.Measure(CaptureStage.Finalization);
            process.StandardInput.BaseStream.FlushAsync(cancellationToken).GetAwaiter().GetResult();
            process.StandardInput.Close();
            var exitCode = FfmpegProcess.WaitForExitAsync(process, cancellationToken).GetAwaiter().GetResult();
            var standardError = standardErrorTask.GetAwaiter().GetResult();
            _ = standardOutputTask.GetAwaiter().GetResult();
            if (exitCode != 0 || !File.Exists(videoPath))
                throw new InvalidOperationException(AppStrings.Format(AppStrings.TempCaptureFailedFormat, exitCode, standardError));
            var minimumDuration = TimeSpan.FromSeconds(1d / request.FramesPerSecond);
            return new RecordedSession(videoPath, request.OutputSize, request.FramesPerSecond,
                captureDuration < minimumDuration ? minimumDuration : captureDuration, Interlocked.Read(ref _framesWritten)) { UsesTimeGrid = true };
        }
        catch (Exception exception)
        {
            initialized.TrySetException(exception);
            if (!cancellationToken.IsCancellationRequested && exception is not OperationCanceledException &&
                initialized.Task.IsCompletedSuccessfully && Interlocked.Read(ref _framesWritten) > 0)
            {
                // Stop producing, close stdin normally and verify only the frames actually written.
                // Recovery never stretches those frames across the time spent stalled or finalizing.
                using var recoveryTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                recoveryTimeout.CancelAfter(TimeSpan.FromSeconds(10));
                try
                {
                    process.StandardInput.Close();
                    var exitCode = FfmpegProcess.WaitForExitAsync(process, recoveryTimeout.Token).GetAwaiter().GetResult();
                    _ = standardOutputTask.GetAwaiter().GetResult();
                    var error = standardErrorTask.GetAwaiter().GetResult();
                    if (exitCode != 0) throw new InvalidDataException(error);
                    var count = Interlocked.Read(ref _framesWritten);
                    var partial = new RecordedSession(videoPath, request.OutputSize, request.FramesPerSecond,
                        CaptureTimeGrid.FrameTime(count, request.FramesPerSecond), count)
                    {
                        UsesTimeGrid = true,
                        StopReason = exception is CaptureFailureException failure ? failure.Reason : CaptureStopReason.AcquisitionFailure,
                        InterruptionDetail = exception.Message,
                    };
                    CaptureFileVerifier.VerifyAsync(_toolchain, partial, recoveryTimeout.Token).GetAwaiter().GetResult();
                    cancellationToken.ThrowIfCancellationRequested();
                    return partial;
                }
                catch (Exception recoveryError)
                {
                    Trace.TraceError("Capture recovery failed: {0}; original failure: {1}", recoveryError, exception);
                }
            }
            FfmpegProcess.TerminateAsync(process).GetAwaiter().GetResult();
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        finally { diagnostics?.ObserveStorage(videoPath); }
    }
    private static void AcquireInitialFrame(ICaptureFrameSource source, byte[] frame, CancellationToken cancellationToken)
    {
        while (!source.TryAcquireLatest(16))
        {
            cancellationToken.ThrowIfCancellationRequested();
            cancellationToken.WaitHandle.WaitOne(1);
        }

        source.CopyCurrentFrame(frame);
    }

    private static void SettleInitialFrame(ICaptureFrameSource source, byte[] frame, CancellationToken cancellationToken)
    {
        var deadline = Stopwatch.GetTimestamp() + (long)(InitialFrameSettleTime.TotalSeconds * Stopwatch.Frequency);
        while (Stopwatch.GetTimestamp() < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (source.TryAcquireLatest(16)) source.CopyCurrentFrame(frame);
            cancellationToken.WaitHandle.WaitOne(1);
        }
    }

    private static int ValidateFps(int framesPerSecond) => framesPerSecond is 5 or 10 or 15 or 20 or 30
        ? framesPerSecond
        : throw new ArgumentOutOfRangeException(nameof(framesPerSecond));

    private static void EnsureDiskSpace(string path, long requiredBytes)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path)) ?? throw new IOException(AppStrings.StorageDeviceUnavailable);
        if (new DriveInfo(root).AvailableFreeSpace < Math.Max(requiredBytes, 100_000_000))
        {
            throw new CaptureFailureException(CaptureStopReason.StorageFailure, AppStrings.DiskSpaceLow);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        Interlocked.Exchange(ref _stopRequested, 1);
        _stopSignal.Set();
        if (_captureTask is not null)
        {
            _lifetimeCancellation?.Cancel();
            try
            {
                await _captureTask.ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }

        if (_process is not null)
        {
            await FfmpegProcess.TerminateAsync(_process).ConfigureAwait(false);
            _process.Dispose();
        }

        _lifetimeCancellation?.Dispose();
        _stopSignal.Dispose();
    }
}
