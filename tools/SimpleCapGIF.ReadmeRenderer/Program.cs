using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SimpleCapGIF.App;
using SimpleCapGIF.App.ViewModels;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Localization;

namespace SimpleCapGIF.ReadmeRenderer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length is < 2 or > 4) throw new ArgumentException("Provide culture, PNG path, optional UI state and optional scale.");

        UiCultureResolver.ApplyFromWindows(CultureInfo.GetCultureInfo(args[0]));
        var application = new Application();
        application.Resources["PanelBrush"] = new SolidColorBrush(Color.FromArgb(0xF2, 0x1B, 0x1D, 0x22));
        application.Resources["AccentBrush"] = Brushes.Black;

        var viewModel = new MainWindowViewModel();
        if (args.Length >= 3)
        {
            viewModel.State = Enum.Parse<CaptureUiState>(args[2]);
            viewModel.EstimatedBytes = 30_100_000;
            viewModel.StatusText = AppStrings.Format(AppStrings.SavedSizeRetryFormat, 30.1);
            viewModel.NoticeText = AppStrings.SaveSettingsError;
        }
        var window = new ToolbarWindow { DataContext = viewModel };
        var root = (FrameworkElement)window.FindName("ToolbarRoot");
        if (args.Length == 2) { root.Width = 560; root.Height = 84; }
        root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        root.Arrange(new Rect(root.DesiredSize));
        root.UpdateLayout();

        var scale = args.Length == 4 ? double.Parse(args[3], CultureInfo.InvariantCulture) : 2;
        if (!double.IsFinite(scale) || scale is < 1 or > 2) throw new ArgumentOutOfRangeException(nameof(args));
        var width = Math.Max(1, (int)Math.Ceiling(root.ActualWidth * scale));
        var height = Math.Max(1, (int)Math.Ceiling(root.ActualHeight * scale));
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(scale, scale));
            context.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var outputPath = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        using var stream = File.Create(outputPath);
        encoder.Save(stream);
        window.Close();
    }
}
