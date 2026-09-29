using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Capture;
using SimpleCapGIF.Windows.Display;
using SimpleCapGIF.Windows.Encoding;

internal static partial class DesktopBenchmark
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    [LibraryImport("user32.dll")]
    private static partial nint SetThreadDpiAwarenessContext(nint context);
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect { internal int Left, Top, Right, Bottom; }
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out WindowRect rectangle);
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    internal static Task RunAsync(string[] args, bool reference = false)
    {
        if (args.Length is < 6 or > 7) throw new ArgumentException("--desktop <runtime-root> <new-output-dir> <width> <height> <fps> <seconds> [monitor-device-name]");
        var toolchain = reference ? FfmpegToolchain.ResolveReferenceForComparison(Path.GetFullPath(args[0])) : FfmpegToolchain.Resolve(Path.GetFullPath(args[0]));
        var output = Path.GetFullPath(args[1]);
        if (Directory.Exists(output)) throw new IOException("Use a fresh output directory.");
        var width = int.Parse(args[2], CultureInfo.InvariantCulture);
        var height = int.Parse(args[3], CultureInfo.InvariantCulture);
        var fps = int.Parse(args[4], CultureInfo.InvariantCulture);
        var seconds = int.Parse(args[5], CultureInfo.InvariantCulture);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
            SetThreadDpiAwarenessContext(-4); // Per-monitor-v2; coordinates below are physical pixels.
            var monitor = args.Length == 7 ? MonitorService.GetMonitors().Single(m => m.DeviceName == args[6]) : MonitorService.GetMonitorAtCursor();
            var region = new PixelRect(monitor.Bounds.X + 64, monitor.Bounds.Y + 64, width, height);
            if (!monitor.Bounds.Contains(region)) { completion.SetException(new ArgumentException("Fixture does not fit on the selected monitor.")); return; }
            var fixture = new Fixture();
            var window = new Window { Title = "SimpleCapGIF synthetic capture benchmark", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                Width = width, Height = height, Topmost = true, ShowActivated = false, ShowInTaskbar = false, Content = fixture };
            window.Loaded += async (_, _) =>
            {
                try
                {
                    if (!SetWindowPos(new WindowInteropHelper(window).Handle, -1, region.X, region.Y, width, height, 0x10)) throw new IOException("Could not place the fixture.");
                    Directory.CreateDirectory(output);
                    await toolchain.VerifyAsync();
                    await Task.Delay(500);
                    if (!GetWindowRect(new WindowInteropHelper(window).Handle, out var actual)) throw new IOException("Window rectangle unavailable.");
                    Console.WriteLine($"Requested {region}; actual HWND {actual.Left},{actual.Top} {actual.Right - actual.Left}x{actual.Bottom - actual.Top}; fixture DIP {fixture.ActualWidth}x{fixture.ActualHeight}");
                    region = new PixelRect(actual.Left, actual.Top, actual.Right - actual.Left, actual.Bottom - actual.Top);
                    if (!monitor.Bounds.Contains(region)) throw new IOException("Actual fixture rectangle is outside its monitor.");
                    var bitmap = new RenderTargetBitmap((int)fixture.ActualWidth, (int)fixture.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(fixture);
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(bitmap));
                    using (var file = File.Create(Path.Combine(output, "fixture.png"))) png.Save(file);
                    var rows = new List<object>();
                    for (var iteration = 0; iteration < 4; iteration++)
                    {
                        fixture.Restart();
                        var sessionPath = Path.Combine(output, $"run-{iteration}");
                        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(seconds + 60));
                        await using var estimator = new FfmpegSampleEstimator(toolchain, AnimationFormat.WebP, Path.Combine(sessionPath, "estimate"), _ => { });
                        await using var capture = new DxgiCaptureSession(toolchain, estimator);
                        var start = Stopwatch.StartNew();
                        await capture.StartAsync(new CaptureRequest(region, new PixelSize(width, height), fps, sessionPath), timeout.Token);
                        var startMs = start.Elapsed.TotalMilliseconds;
                        await Task.Delay(TimeSpan.FromSeconds(seconds), timeout.Token);
                        var stop = Stopwatch.StartNew();
                        var recorded = await capture.StopAsync(timeout.Token);
                        var finalizeMs = stop.Elapsed.TotalMilliseconds;
                        var result = await new FfmpegAnimationEncoder(toolchain, AnimationFormat.WebP).EncodeAsync(recorded, Path.Combine(sessionPath, "result.webp"), null, timeout.Token);
                        var complete = recorded.StopReason == CaptureStopReason.Completed
                            && Math.Abs(recorded.Duration.TotalSeconds - seconds) <= 1d / fps + 0.1;
                        rows.Add(new { iteration, warmup = iteration == 0, complete, stopReason = recorded.StopReason.ToString(), startMs, finalizeMs, stopToSavedMs = stop.Elapsed.TotalMilliseconds, recorded.FrameCount, duration = recorded.Duration.TotalSeconds, result.Bytes });
                        await File.WriteAllTextAsync(Path.Combine(output, "desktop-results.json"), JsonSerializer.Serialize(new
                        {
                            scope = "Real DXGI capture of an app-owned synthetic WPF window; not a game benchmark",
                            width, height, fps, seconds, monitor = monitor.DeviceName, dpi = monitor.DpiX, hdr = MonitorService.IsHdrEnabled(monitor),
                            runtime = toolchain.Root, reference, rows,
                        }, JsonOptions));
                        Console.WriteLine($"Desktop run {iteration}: {recorded.FrameCount} frames / {recorded.Duration.TotalSeconds:F3}s; stop-to-saved {stop.Elapsed.TotalMilliseconds:F2} ms");
                        if (!complete) throw new InvalidDataException($"Desktop comparison did not complete its requested duration: {recorded.StopReason}, {recorded.Duration.TotalSeconds:F3}s. Evidence retained; do not treat this as a successful performance sample.");
                    }
                    completion.TrySetResult();
                }
                catch (Exception exception) { completion.TrySetException(exception); }
                finally { fixture.Stop(); window.Close(); Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            };
            window.Show();
            Dispatcher.Run();
            }
            catch (Exception exception) { completion.TrySetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private sealed class Fixture : FrameworkElement
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly DispatcherTimer _timer;
        internal Fixture()
        {
            _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => InvalidateVisual(), Dispatcher);
        }
        internal void Restart() => _clock.Restart();
        internal void Stop() => _timer.Stop();
        protected override void OnRender(DrawingContext context)
        {
            var seconds = _clock.Elapsed.TotalSeconds;
            context.DrawRectangle(((int)seconds % 2) == 0 ? Brushes.DarkSlateBlue : Brushes.DarkSlateGray, null, new Rect(RenderSize));
            context.DrawRectangle(Brushes.Orange, null, new Rect((seconds * 170) % Math.Max(1, ActualWidth - 100), ActualHeight / 2, 100, 80));
            var text = new FormattedText($"Synthetic DXGI fixture  {seconds:F3} s", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Consolas"), 24, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            context.DrawText(text, new Point(20, 20));
        }
    }
}
