using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SimpleCapGIF.App;
using SimpleCapGIF.App.ViewModels;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Localization;

namespace SimpleCapGIF.IntegrationTests;

public sealed class LocalizedToolbarLayoutTests
{
    [Fact]
    public void EveryCultureLoadsLocalizedToolbarWithoutClippingItsRightEdge()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var application = Application.Current ?? new Application();
                application.Resources["PanelBrush"] = new SolidColorBrush(Color.FromRgb(27, 29, 34));
                application.Resources["AccentBrush"] = Brushes.Black;

                foreach (var culture in UiCultureResolver.SupportedCultures)
                {
                    CultureInfo.CurrentUICulture = culture;
                    using var scope = new ToolbarScope();
                    var toolbar = scope.Window;
                    toolbar.DataContext = new MainWindowViewModel();
                    var root = Assert.IsType<Border>(toolbar.FindName("ToolbarRoot"));
                    root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    root.Arrange(new Rect(root.DesiredSize));
                    root.UpdateLayout();

                    var record = Assert.IsType<Button>(toolbar.FindName("RecordButton"));
                    var fullScreen = Assert.IsType<Button>(toolbar.FindName("FullScreenButton"));
                    var exit = Assert.IsType<Button>(toolbar.FindName("ExitButton"));
                    var settings = Assert.IsType<Button>(toolbar.FindName("SettingsButton"));
                    var frameRate = Assert.IsType<ComboBox>(toolbar.FindName("FrameRateComboBox"));
                    var manualAutomaticStop = Assert.IsType<MenuItem>(toolbar.FindName("ManualAutomaticStopMenuItem"));
                    var thirtySecondAutomaticStop = Assert.IsType<MenuItem>(toolbar.FindName("ThirtySecondAutomaticStopMenuItem"));

                    Assert.Equal(AppStrings.Record, record.ToolTip);
                    Assert.Equal(AppStrings.Record, AutomationProperties.GetName(record));
                    Assert.Equal(AppStrings.FullScreen, fullScreen.Content);
                    Assert.Equal(AppStrings.Exit, exit.ToolTip);
                    Assert.Equal(AppStrings.Exit, AutomationProperties.GetName(exit));
                    Assert.Equal(AppStrings.Settings, settings.ToolTip);
                    Assert.Equal(AppStrings.Settings, AutomationProperties.GetName(settings));
                    Assert.True(record.ActualWidth > 0 && frameRate.ActualWidth > 0 && settings.ActualWidth > 0 && exit.ActualWidth > 0, culture.Name);
                    toolbar.SetRecordingPreferences(RecordingPreferences.Default with { AutomaticStopSeconds = 30 });
                    Assert.False(manualAutomaticStop.IsChecked);
                    Assert.True(thirtySecondAutomaticStop.IsChecked);

                    var exitRight = exit.TranslatePoint(new Point(exit.ActualWidth, 0), root).X;
                    var frameRateRight = frameRate.TranslatePoint(new Point(frameRate.ActualWidth, 0), root).X;
                    Assert.InRange(Math.Abs(exitRight - frameRateRight), 0, 0.01);

                    var viewModel = Assert.IsType<MainWindowViewModel>(toolbar.DataContext);
                    var actionOrigin = record.TranslatePoint(new Point(0, 0), root);
                    var selectingWidth = toolbar.MeasurePhysicalSize(1, 1).Width;
                    viewModel.StatusText = AppStrings.Format(AppStrings.SavedSizeRetryFormat, 30.1);
                    viewModel.NoticeText = AppStrings.SaveSettingsError;
                    viewModel.State = SimpleCapGIF.Core.Models.CaptureUiState.Completed;
                    var completedWidth = toolbar.MeasurePhysicalSize(1, 1).Width;
                    Assert.True(completedWidth <= selectingWidth, $"{culture.Name}: Completed {completedWidth} exceeds Selecting {selectingWidth}; edge clamping would move the action slot.");
                    root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    root.Arrange(new Rect(root.DesiredSize));
                    root.UpdateLayout();
                    var openResult = Assert.IsType<Button>(toolbar.FindName("OpenResultButton"));
                    var recordAgain = Assert.IsType<Button>(toolbar.FindName("RecordAgainButton"));
                    Assert.Equal(actionOrigin, recordAgain.TranslatePoint(new Point(0, 0), root));
                    Assert.Equal(AppStrings.Record, AutomationProperties.GetName(recordAgain));
                    Assert.True(recordAgain.IsVisible || recordAgain.ActualWidth > 0);
                    Assert.Equal(AppStrings.OpenSavedFile, openResult.ToolTip);
                    Assert.Equal(AppStrings.OpenSavedFile, AutomationProperties.GetName(openResult));
                    Assert.True(openResult.Visibility == Visibility.Visible && openResult.ActualWidth > 0, culture.Name);
                    viewModel.State = SimpleCapGIF.Core.Models.CaptureUiState.Encoding;
                    var attempt = viewModel.BeginEncodingProgress();
                    foreach (var message in new[] { AppStrings.Converting, AppStrings.Verifying })
                    {
                        viewModel.ReportEncodingProgress(attempt, new SimpleCapGIF.Core.Models.EncodeProgress(0, message));
                        root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        root.Arrange(new Rect(root.DesiredSize));
                        root.UpdateLayout();
                        var status = Assert.IsType<TextBlock>(toolbar.FindName("EncodingStatusText"));
                        var cancel = Assert.IsType<Button>(toolbar.FindName("CancelEncodingButton"));
                        Assert.Equal(message, status.Text);
                        Assert.Equal(message, AutomationProperties.GetName(status));
                        Assert.Equal(AppStrings.CancelWithoutSaving, AutomationProperties.GetName(cancel));
                        Assert.True(cancel.TranslatePoint(new Point(cancel.ActualWidth, 0), root).X <= root.ActualWidth, culture.Name);
                    }
                    VerifyRecovery(toolbar, root, viewModel, culture);
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Localized toolbar test timed out.");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static void VerifyRecovery(ToolbarWindow toolbar, FrameworkElement root, MainWindowViewModel viewModel, CultureInfo culture)
    {
        viewModel.State = CaptureUiState.Recovery;
        viewModel.NoticeText = AppStrings.Format(AppStrings.RecoveryAvailableFormat, @"C:\Users\Tester\AppData\Local\SimpleCapGIF\Temp\session");
        root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        root.Arrange(new Rect(root.DesiredSize));
        root.UpdateLayout();
        var retry = Assert.IsType<Button>(toolbar.FindName("RetrySaveButton"));
        Assert.Equal(AppStrings.RetrySave, retry.Content);
        Assert.True(retry.ActualWidth > 0, culture.Name);
        var retries = 0;
        toolbar.RetrySaveRequested += (_, _) => retries++;
        retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, retries);
        Assert.True(root.ActualWidth > 0 && root.ActualWidth <= 600, culture.Name);
        Assert.True(root.ActualHeight > 0 && root.ActualHeight <= 320, culture.Name);
        var outputRoot = Environment.GetEnvironmentVariable("SIMPLECAPGIF_UI_VERIFICATION_ROOT");
        if (string.IsNullOrWhiteSpace(outputRoot)) return;
        Directory.CreateDirectory(outputRoot);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth), (int)Math.Ceiling(root.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(outputRoot, "recovery-" + culture.Name + ".png"));
        encoder.Save(stream);
    }

    private sealed class ToolbarScope : IDisposable
    {
        public ToolbarWindow Window { get; } = new();
        public void Dispose() => Window.Close();
    }
}
