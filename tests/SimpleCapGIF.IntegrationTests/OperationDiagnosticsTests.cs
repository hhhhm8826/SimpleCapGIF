using System.Diagnostics;
using System.IO;
using System.Text.Json;
using SimpleCapGIF.Windows.Capture;

namespace SimpleCapGIF.IntegrationTests;

public sealed class OperationDiagnosticsTests
{
    [Fact]
    public void AggregatesStayBoundedAndRestoreNestedContext()
    {
        var directory = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-diagnostics-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var outer = new OperationDiagnostics(directory, "outer"))
            {
                using (var inner = new OperationDiagnostics(directory, "inner"))
                {
                    for (var index = 0; index < 100_000; index++)
                    {
                        inner.Record(CaptureStage.MapWait, TimeSpan.FromMilliseconds(2));
                        inner.RecordedFrame(index, Stopwatch.GetTimestamp(), Stopwatch.GetTimestamp(), false);
                    }
                    inner.Frame(true);
                    inner.Frame(false);
                    inner.Written(1024);
                    using var process = Process.GetCurrentProcess();
                    for (var index = 0; index < 40; index++) inner.Track(process, "test");
                }
                Assert.Same(outer, OperationDiagnostics.Current);
            }
            Assert.Null(OperationDiagnostics.Current);
            using var report = JsonDocument.Parse(File.ReadAllText(Directory.GetFiles(directory, "inner-*.json").Single()));
            var root = report.RootElement;
            Assert.Equal(32, root.GetProperty("processes").GetArrayLength());
            Assert.Equal(9, root.GetProperty("omittedProcesses").GetInt32());
            Assert.Equal(1, root.GetProperty("freshFrames").GetInt64());
            Assert.Equal(1, root.GetProperty("reusedFrames").GetInt64());
            Assert.Equal(1024, root.GetProperty("bytesWritten").GetInt64());
            Assert.Equal(256, root.GetProperty("frameSamples").GetArrayLength());
            Assert.Equal(99_744, root.GetProperty("omittedFrameSamples").GetInt64());
            Assert.Equal(99_744, root.GetProperty("frameSamples")[0].GetProperty("Index").GetInt64());
            var metric = root.GetProperty("stages").EnumerateArray().Single(stage => stage.GetProperty("name").GetString() == "MapWait").GetProperty("data");
            Assert.Equal(100_000, metric.GetProperty("Count").GetInt64());
            Assert.Equal(32, metric.GetProperty("Histogram").GetArrayLength());
            Assert.Equal(100_000, metric.GetProperty("Histogram").EnumerateArray().Sum(bucket => bucket.GetInt64()));
            Assert.Equal(200_000, metric.GetProperty("TotalMs").GetDouble());
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Fact]
    public void UnwritableDiagnosticDestinationDoesNotFailRecording()
    {
        var file = Path.GetTempFileName();
        try
        {
            using var diagnostics = new OperationDiagnostics(file, "capture");
            diagnostics.Record(CaptureStage.PipeWrite, TimeSpan.FromMilliseconds(3));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void DisabledModeDoesNotEnableExperimentalOverrides()
    {
        var previous = Environment.GetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT");
        try
        {
            Environment.SetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT", null);
            Assert.Null(OperationDiagnostics.Begin("capture"));
        }
        finally { Environment.SetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT", previous); }
    }
}
