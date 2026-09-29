using System.Diagnostics;
using System.Text.Json;

namespace SimpleCapGIF.Windows.Capture;

internal enum CaptureStage
{
    Acquire, GpuSubmission, MapWait, CpuCopy, Cursor, Sample, PipeWrite,
    Initialization, Finalization, Encode, Verification, FrameInterval, StartToFirstFrame, StopToSupplyEnd, FrameAge,
}

// Opt-in, fixed-size aggregates. No per-frame strings, events or file writes.
internal sealed class OperationDiagnostics : IDisposable
{
    private static readonly AsyncLocal<OperationDiagnostics?> Ambient = new();
    private readonly OperationDiagnostics? _previous;
    private readonly string _directory;
    private readonly string _operation;
    private readonly object _sync = new();
    private readonly Metric[] _metrics = Enumerable.Range(0, Enum.GetValues<CaptureStage>().Length).Select(_ => new Metric()).ToArray();
    private readonly List<ProcessMetric> _processes = new(32);
    private readonly Process _app = Process.GetCurrentProcess();
    private readonly Timer _sampler;
    private readonly long _started = Stopwatch.GetTimestamp();
    private long _freshFrames;
    private long _reusedFrames;
    private long _writtenFrames;
    private long _bytesWritten;
    private long _desktopUpdates;
    private long _accumulatedDesktopFrames;
    private long _pointerOnlyUpdates;
    private long _catchUpFrames;
    private readonly FrameSample[] _frames = new FrameSample[256];
    private long _frameSamples;
    private int _omittedProcesses;
    private int? _targetFps;
    private int? _width;
    private int? _height;
    private long? _temporaryBytes;
    private long? _freeDiskBytes;
    private bool _disposed;

    internal static OperationDiagnostics? Current => Ambient.Value;
    internal bool DisableCursor { get; }
    internal bool DisableSamples { get; }

    internal static OperationDiagnostics? Begin(string operation)
    {
        var directory = Environment.GetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT");
        if (string.IsNullOrWhiteSpace(directory)) return null;
        return new OperationDiagnostics(directory, operation);
    }

    internal OperationDiagnostics(string directory, string operation)
    {
        _directory = directory;
        _operation = operation;
        _previous = Ambient.Value;
        Ambient.Value = this;
        DisableCursor = Environment.GetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_NO_CURSOR") == "1";
        DisableSamples = Environment.GetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_NO_SAMPLES") == "1";
        Track(_app, "app");
        _sampler = new Timer(_ => SampleProcesses(), null, 100, 100);
    }

    internal Measurement Measure(CaptureStage stage) => new(this, stage);

    internal void DesktopUpdate(uint accumulatedFrames, bool presented)
    {
        if (presented) Interlocked.Increment(ref _desktopUpdates);
        else Interlocked.Increment(ref _pointerOnlyUpdates);
        Interlocked.Add(ref _accumulatedDesktopFrames, accumulatedFrames);
    }

    internal void Repeat() => Interlocked.Increment(ref _catchUpFrames);

    internal void RecordedFrame(long index, long acquiredAt, long writeStartedAt, bool repeated)
    {
        lock (_sync)
        {
            if (_disposed) return;
            _frames[_frameSamples++ % _frames.Length] = new FrameSample(index,
                Stopwatch.GetElapsedTime(_started, acquiredAt).TotalMilliseconds,
                Stopwatch.GetElapsedTime(_started, writeStartedAt).TotalMilliseconds, repeated);
        }
    }

    internal void ConfigureCapture(int fps, int width, int height)
    {
        _targetFps = fps; _width = width; _height = height;
    }

    internal void ObserveStorage(string file)
    {
        try
        {
            _temporaryBytes = File.Exists(file) ? new FileInfo(file).Length : null;
            var root = Path.GetPathRoot(Path.GetFullPath(file));
            if (root is not null) _freeDiskBytes = new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) { }
    }

    internal void Record(CaptureStage stage, TimeSpan elapsed)
    {
        lock (_sync)
        {
            if (_disposed) return;
            _metrics[(int)stage].Add(Math.Max(0, elapsed.TotalMilliseconds));
        }
    }

    internal void Frame(bool fresh)
    {
        if (fresh) Interlocked.Increment(ref _freshFrames);
        else Interlocked.Increment(ref _reusedFrames);
    }

    internal void Written(int bytes)
    {
        Interlocked.Increment(ref _writtenFrames);
        Interlocked.Add(ref _bytesWritten, bytes);
    }

    internal void Track(Process process, string role)
    {
        lock (_sync)
        {
            if (_disposed) return;
            if (_processes.Count >= 32) { _omittedProcesses++; return; }
            var metric = new ProcessMetric(process, role);
            metric.Sample();
            _processes.Add(metric);
        }
    }

    private void SampleProcesses()
    {
        lock (_sync)
        {
            if (_disposed) return;
            foreach (var process in _processes) process.Sample();
        }
    }

    public void Dispose()
    {
        _sampler.Dispose();
        lock (_sync)
        {
            if (_disposed) return;
            SampleProcesses();
            _disposed = true;
            Ambient.Value = _previous;
            try
            {
                Directory.CreateDirectory(_directory);
                var report = new
                {
                    schema = 1, operation = _operation, elapsedMs = Stopwatch.GetElapsedTime(_started).TotalMilliseconds,
                    timingKind = "CPU wall time; GpuSubmission is not GPU execution time; histogram bounds in ms",
                    resourceSamplingMs = 100, processLimit = 32, omittedProcesses = _omittedProcesses,
                    disableCursor = DisableCursor, disableSamples = DisableSamples,
                    freshFrames = _freshFrames, reusedFrames = _reusedFrames, writtenFrames = _writtenFrames, bytesWritten = _bytesWritten,
                    desktopUpdates = _desktopUpdates, accumulatedDesktopFrames = _accumulatedDesktopFrames, pointerOnlyUpdates = _pointerOnlyUpdates, catchUpFrames = _catchUpFrames,
                    frameSamples = Enumerable.Range(0, (int)Math.Min(_frameSamples, _frames.Length)).Select(index =>
                        _frames[(Math.Max(0, _frameSamples - _frames.Length) + index) % _frames.Length]),
                    omittedFrameSamples = Math.Max(0, _frameSamples - _frames.Length),
                    targetFps = _targetFps, width = _width, height = _height, temporaryFileBytes = _temporaryBytes, finalObservedFreeDiskBytes = _freeDiskBytes,
                    stages = Enum.GetValues<CaptureStage>().Select(stage => new { name = stage.ToString(), data = _metrics[(int)stage] }),
                    processes = _processes.Select(process => process.Snapshot()),
                };
                File.WriteAllText(Path.Combine(_directory, $"{_operation}-{Guid.NewGuid():N}.json"), JsonSerializer.Serialize(report));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Trace.WriteLine($"Diagnostic summary unavailable: {exception.GetType().Name}");
            }
            finally { _app.Dispose(); }
        }
    }

    internal readonly struct Measurement : IDisposable
    {
        private readonly OperationDiagnostics _owner;
        private readonly CaptureStage _stage;
        private readonly long _start;
        internal Measurement(OperationDiagnostics owner, CaptureStage stage)
        {
            _owner = owner; _stage = stage; _start = Stopwatch.GetTimestamp();
        }
        public void Dispose() => _owner.Record(_stage, Stopwatch.GetElapsedTime(_start));
    }

    private sealed class Metric
    {
        public long Count { get; private set; }
        public double TotalMs { get; private set; }
        public double MaxMs { get; private set; }
        // Buckets: <= 0.001 * 2^i ms, last bucket includes overflow.
        public long[] Histogram { get; } = new long[32];
        internal void Add(double milliseconds)
        {
            Count++; TotalMs += milliseconds; MaxMs = Math.Max(MaxMs, milliseconds);
            var bucket = milliseconds <= 0.001 ? 0 : Math.Min(31, (int)Math.Ceiling(Math.Log2(milliseconds / 0.001)));
            Histogram[bucket]++;
        }
    }

    private readonly record struct FrameSample(long Index, double AcquiredAtMs, double WriteStartedAtMs, bool Repeated);

    private sealed class ProcessMetric(Process process, string role)
    {
        private int _samples;
        private double? _initialCpu;
        private double? _cpuMs;
        private long? _privateBytes;
        private long? _workingSet;
        private int? _handles;
        internal void Sample()
        {
            try
            {
                process.Refresh();
                var cpu = process.TotalProcessorTime.TotalMilliseconds;
                _initialCpu ??= cpu;
                _cpuMs = cpu - _initialCpu.Value;
                _privateBytes = Math.Max(_privateBytes ?? 0, process.PrivateMemorySize64);
                _workingSet = Math.Max(_workingSet ?? 0, process.WorkingSet64);
                _handles = Math.Max(_handles ?? 0, process.HandleCount);
                _samples++;
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
        }
        internal object Snapshot() => new { role, samples = _samples, cpuMs = _cpuMs, sampledPeakPrivateBytes = _privateBytes, sampledPeakWorkingSetBytes = _workingSet, sampledPeakHandles = _handles };
    }
}
