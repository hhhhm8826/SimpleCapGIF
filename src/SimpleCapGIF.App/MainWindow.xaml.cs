using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using SimpleCapGIF.App.ViewModels;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;
using SimpleCapGIF.Windows.Capture;
using SimpleCapGIF.Windows.Display;
using SimpleCapGIF.Windows.Encoding;
using SimpleCapGIF.Windows.Storage;
using SimpleCapGIF.Windows.Interop;
using SimpleCapGIF.Localization;
using Microsoft.Win32;

namespace SimpleCapGIF.App;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "WPF Window owns and disposes recording resources from its Closing lifecycle.")]
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel = new();
    private readonly ToolbarPlacementService _placementService = new();
    private readonly CaptureStateMachine _stateMachine = new();
    private readonly OutputSizeEstimator _sizeEstimator = new();
    private readonly SessionStorage _sessionStorage = SessionStorage.CreateDefault();
    private readonly DispatcherTimer _statisticsTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly Dictionary<string, double> _calibrationRatios = [];
    private readonly SemaphoreSlim _commandGate = new(1, 1);
    private MonitorDescriptor? _monitor;
    private JsonSettingsStore? _settingsStore;
    private FfmpegToolchain? _toolchain;
    private DxgiCaptureSession? _captureSession;
    private FfmpegSampleEstimator? _sampleEstimator;
    private ToolbarWindow? _toolbarWindow;
    private CancellationTokenSource? _operationCancellation;
    private CancellationTokenSource? _completionCancellation;
    private CancellationTokenSource? _automaticStopCancellation;
    private GlobalHotKeyService? _globalHotKeys;
    private RecordingPreferences _recordingPreferences = RecordingPreferences.Default;
    private string? _lastOutputPath;
    private long _lastOutputBytes;
    private string? _lastOutputInterruptionNotice;
    private long _clipboardGeneration;
    private PixelRect? _customRegion;
    private OutputPreset _customPreset = CaptureSettings.Default.OutputPreset;
    private bool _customPresetUserSelected;
    private OutputPreset _acceptedPreset = CaptureSettings.Default.OutputPreset;
    private bool _acceptedPresetUserSelected;
    private string? _sessionDirectory;
    private FileStream? _sessionLease;
    private RecordedSession? _pendingRecording;
    private bool _recoveryPreserved;
    private string _saveFolder = string.Empty;
    private bool _isFullScreen;
    private bool _allowClose;
    private bool _closingInProgress;
    private CancellationTokenSource? _settingsDebounce;
    private readonly SessionGeneration _sessionGeneration = new();
    private bool _borderCaptureExcluded;
    private Exception? _captureExclusionError;
    private PixelRect? _moveStartRegion;
    private PixelPoint? _moveStartCursor;
    private PixelPoint? _toolbarSelectingOrigin;
    private bool _deferSelectingToolbarPlacement;
    private bool _suppressPresetResponse;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(OnRegionDragCompleted));
        _statisticsTimer.Tick += OnStatisticsTick;
        _viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(MainWindowViewModel.Region) or nameof(MainWindowViewModel.State) or nameof(MainWindowViewModel.IsPerformanceWarning)) UpdateVisualLayout();
            if (args.PropertyName == nameof(MainWindowViewModel.SelectedPreset)) OnSelectedPresetChanged();
        };
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            WindowCaptureExclusionService.Exclude(new WindowInteropHelper(this).Handle);
            _borderCaptureExcluded = true;
        }
        catch (Exception exception)
        {
            _captureExclusionError = exception;
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_captureExclusionError is not null) throw _captureExclusionError;
            _monitor = MonitorService.GetMonitorAtCursor();
            PositionBorderWindow();
            _sessionStorage.CleanupOrphans(DateTimeOffset.UtcNow);
            _settingsStore = new JsonSettingsStore(_sessionStorage.SettingsPath);
            var settings = await _settingsStore.LoadAsync();
            foreach (var pair in settings.CalibrationRatios) _calibrationRatios[pair.Key] = pair.Value;
            _suppressPresetResponse = true;
            _viewModel.ApplySettings(settings.Capture);
            _recordingPreferences = settings.Recording?.Validate() ?? RecordingPreferences.Default;
            _saveFolder = settings.SaveFolder;

            var monitors = MonitorService.GetMonitors();
            var restored = RegionRestoreService.Restore(settings.LastCustomRegion, settings.LastCustomRegionSize,
                monitors.Select(m => new RegionRestoreService.Monitor(m.PersistentId, m.Bounds)).ToArray(),
                new RegionRestoreService.Monitor(_monitor.PersistentId, _monitor.Bounds));
            _monitor = monitors.FirstOrDefault(m => m.Bounds == restored.Monitor.Bounds) ?? _monitor;
            PositionBorderWindow();
            _viewModel.Region = restored.Region;
            _customRegion = _viewModel.Region;
            _customPreset = _viewModel.SelectedPreset;
            _customPresetUserSelected = _viewModel.Settings.PresetUserSelected;
            _acceptedPreset = _customPreset;
            _acceptedPresetUserSelected = _customPresetUserSelected;
            _suppressPresetResponse = false;
            if (!Directory.Exists(_saveFolder))
            {
                if (!PromptForSaveFolder())
                {
                    _allowClose = true;
                    Close();
                    return;
                }

                await SaveSettingsAsync();
            }

            CreateToolbarWindow();
            InitializeGlobalHotKeys();
            UpdateVisualLayout();
        }
        catch (Exception exception)
        {
            ShowError(AppStrings.StartAppError, exception);
            Close();
        }
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e) => UpdateVisualLayout();

    private void OnHandleDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_monitor is null || _viewModel.State != CaptureUiState.Selecting || _isFullScreen || sender is not Thumb { Tag: string tag } || !Enum.TryParse<ResizeHandle>(tag, out var handle)) return;
        if (handle == ResizeHandle.Move && _moveStartRegion is not null && _moveStartCursor is not null)
        {
            var cursor = MonitorService.GetCursorPosition();
            var proposed = new PixelRect(
                _moveStartRegion.Value.X + cursor.X - _moveStartCursor.Value.X,
                _moveStartRegion.Value.Y + cursor.Y - _moveStartCursor.Value.Y,
                _moveStartRegion.Value.Width,
                _moveStartRegion.Value.Height);
            if (MonitorService.TryGetMonitorContaining(proposed, out var targetMonitor))
            {
                if (targetMonitor.Handle != _monitor.Handle) SetActiveMonitor(targetMonitor);
                _viewModel.Region = proposed;
            }
            else
            {
                _viewModel.Region = proposed.ClampInside(_monitor.Bounds);
            }

            _customRegion = _viewModel.Region;
            return;
        }

        var deltaX = (int)Math.Round(e.HorizontalChange * _monitor.ScaleX, MidpointRounding.AwayFromZero);
        var deltaY = (int)Math.Round(e.VerticalChange * _monitor.ScaleY, MidpointRounding.AwayFromZero);
        _viewModel.Region = SelectionRegionService.ApplyDelta(_viewModel.Region, _monitor.Bounds, handle, deltaX, deltaY);
        _customRegion = _viewModel.Region;
        SetAcceptedPreset(OutputPreset.Original, userSelected: true);
    }

    private void OnMoveDragStarted(object sender, DragStartedEventArgs e)
    {
        if (_viewModel.State != CaptureUiState.Selecting || _isFullScreen) return;
        _moveStartRegion = _viewModel.Region;
        _moveStartCursor = MonitorService.GetCursorPosition();
    }

    private void OnMoveDragCompleted(object sender, DragCompletedEventArgs e)
    {
        _moveStartRegion = null;
        _moveStartCursor = null;
        _customRegion = _viewModel.Region;
    }

    private void OnRegionDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (_viewModel.State != CaptureUiState.Selecting || _isFullScreen) return;
        _customRegion = _viewModel.Region;
        _ = SaveCommittedSettingsAsync();
    }

    private async Task SaveCommittedSettingsAsync()
    {
        _settingsDebounce?.Cancel();
        using var debounce = new CancellationTokenSource();
        _settingsDebounce = debounce;
        try { await Task.Delay(150, debounce.Token); }
        catch (OperationCanceledException) { return; }
        finally { if (_settingsDebounce == debounce) _settingsDebounce = null; }
        var error = await TrySaveSettingsAsync(SaveSettingsAsync);
        if (error is not null) ShowNotice(AppStrings.SaveSettingsError, error);
    }

    private void OnToggleFullScreenClick(object? sender, EventArgs e)
    {
        if (_monitor is null) return;
        if (_isFullScreen)
        {
            _viewModel.Region = (_customRegion ?? _viewModel.Region).ClampInside(_monitor.Bounds);
            SetAcceptedPreset(_customPreset, _customPresetUserSelected);
        }
        else
        {
            _customRegion = _viewModel.Region;
            _customPreset = _viewModel.SelectedPreset;
            _customPresetUserSelected = _viewModel.Settings.PresetUserSelected;
            _viewModel.Region = _monitor.Bounds;
            SetAcceptedPreset(OutputPreset.Original, userSelected: true);
        }

        _isFullScreen = !_isFullScreen;
        _toolbarWindow?.SetFullScreenState(_isFullScreen);
        UpdateVisualLayout();
    }

    private async void OnChooseFolderClick(object? sender, EventArgs e)
    {
        if (!PromptForSaveFolder()) return;
        try
        {
            await SaveSettingsAsync();
        }
        catch (Exception exception)
        {
            ShowNotice(AppStrings.SaveFolderSettingsError, exception);
        }
    }

    private void OnRecordClick(object? sender, EventArgs e) => _ = StartRecordingAsync();

    private async Task StartRecordingAsync()
    {
        if (_closingInProgress || _viewModel.State is not (CaptureUiState.Selecting or CaptureUiState.Completed)) return;
        if (!await _commandGate.WaitAsync(0)) return;
        try
        {
            if (_closingInProgress || _viewModel.State is not (CaptureUiState.Selecting or CaptureUiState.Completed)) return;
            if (!_borderCaptureExcluded || _toolbarWindow?.IsCaptureExcluded != true)
            {
                throw _captureExclusionError ?? new InvalidOperationException(AppStrings.CaptureUiExclusionUnavailable);
            }

            _completionCancellation?.Cancel();
            ++_clipboardGeneration;
            _viewModel.NoticeText = string.Empty;
            var generation = _sessionGeneration.Advance();
            _toolbarWindow?.CloseMenus();
            _toolchain ??= FfmpegToolchain.Resolve();
            _operationCancellation = new CancellationTokenSource();
            if (_recordingPreferences.StartDelaySeconds > 0)
            {
                _stateMachine.StartCountdown();
                _viewModel.State = CaptureUiState.Countdown;
                for (var remaining = _recordingPreferences.StartDelaySeconds; remaining > 0; remaining--)
                {
                    _viewModel.CountdownSeconds = remaining;
                    await Task.Delay(TimeSpan.FromSeconds(1), _operationCancellation.Token);
                }
            }

            _stateMachine.StartRecording();
            _viewModel.State = CaptureUiState.Recording;
            _viewModel.CountdownSeconds = 0;
            _sessionDirectory = _sessionStorage.CreateSessionDirectory();
            _sessionLease = _sessionStorage.AcquireSessionLease(_sessionDirectory);
            _sampleEstimator = new FfmpegSampleEstimator(
                _toolchain,
                _viewModel.SelectedFormat,
                Path.Combine(_sessionDirectory, "Estimate"),
                sample => Dispatcher.BeginInvoke(() =>
                {
                    if (generation == _sessionGeneration.Current && _viewModel.State == CaptureUiState.Recording)
                        _sizeEstimator.AddSample(sample);
                }));
            _captureSession = new DxgiCaptureSession(_toolchain, _sampleEstimator);
            _viewModel.Elapsed = TimeSpan.Zero;
            _viewModel.EstimatedBytes = 0;
            _viewModel.ActualFramesPerSecond = _viewModel.SelectedFps;
            _viewModel.IsPerformanceWarning = false;
            var outputSize = _viewModel.OutputSize;
            var calibrationKey = GetCalibrationKey();
            var calibration = _calibrationRatios.GetValueOrDefault(calibrationKey, 1d);
            _sizeEstimator.Reset(new EstimateProfile(_viewModel.SelectedFormat, _viewModel.SelectedPreset, outputSize.Width, outputSize.Height, _viewModel.SelectedFps, calibration));
            var request = new CaptureRequest(
                _viewModel.Region,
                outputSize,
                _viewModel.SelectedFps,
                _sessionDirectory,
                _recordingPreferences.IncludeCursor);
            await PrepareDesktopForCaptureAsync(_operationCancellation.Token);
            await _captureSession.StartAsync(request, _operationCancellation.Token);
            _statisticsTimer.Start();
            StartAutomaticStopTimer();
            _ = ObserveCaptureFailureAsync(_captureSession, _operationCancellation.Token);
        }
        catch (OperationCanceledException) when (_operationCancellation?.IsCancellationRequested == true)
        {
            await AbortCurrentOperationAsync();
            ReturnToSelecting();
        }
        catch (Exception exception)
        {
            await AbortCurrentOperationAsync();
            ReturnToSelecting();
            ShowError(AppStrings.StartCaptureError, exception);
        }
        finally
        {
            _commandGate.Release();
        }
    }

    private void OnStopClick(object? sender, EventArgs e) => _ = StopRecordingAsync();

    private async Task StopRecordingAsync(bool retry = false)
    {
        var expectedState = retry ? CaptureUiState.Recovery : CaptureUiState.Recording;
        if (_viewModel.State != expectedState || _toolchain is null || (retry ? _pendingRecording is null : _captureSession is null)) return;
        var generation = _sessionGeneration.Current;
        await _commandGate.WaitAsync();
        var completed = false;
        try
        {
            if (generation != _sessionGeneration.Current || _viewModel.State != expectedState || _toolchain is null || (retry ? _pendingRecording is null : _captureSession is null)) return;
            CancelAutomaticStopTimer();
            _statisticsTimer.Stop();
            if (retry) _stateMachine.RetryEncoding();
            else _stateMachine.StartEncoding();
            _viewModel.State = CaptureUiState.Encoding;
            var encodingAttempt = _viewModel.BeginEncodingProgress();
            _operationCancellation ??= new CancellationTokenSource();
            var recordedSession = retry ? _pendingRecording! : await _captureSession!.StopAsync(_operationCancellation.Token);
            _pendingRecording = recordedSession;
            var estimatedAtStop = _sizeEstimator.GetEstimate(recordedSession.Duration).Bytes;
            if (_captureSession is not null) await _captureSession.DisposeAsync();
            _captureSession = null;
            if (_sampleEstimator is not null)
            {
                await _sampleEstimator.DisposeAsync();
                _sampleEstimator = null;
            }
            Directory.CreateDirectory(_saveFolder);
            var destinationPath = OutputFileNameService.CreateAvailablePath(_saveFolder, _viewModel.SelectedFormat, DateTimeOffset.Now);
            var encoder = new FfmpegAnimationEncoder(_toolchain, _viewModel.SelectedFormat);
            var encodingToken = _operationCancellation.Token;
            var progress = new Progress<EncodeProgress>(value =>
            {
                if (!_closingInProgress && generation == _sessionGeneration.Current && !encodingToken.IsCancellationRequested)
                    _viewModel.ReportEncodingProgress(encodingAttempt, value);
            });
            var result = await encoder.EncodeAsync(recordedSession, destinationPath, progress, encodingToken);
            _viewModel.EndEncodingProgress();
            var calibrationKey = GetCalibrationKey();
            if (_sizeEstimator.HasSample)
            {
                _calibrationRatios[calibrationKey] = OutputSizeEstimator.UpdateCalibration(_calibrationRatios.GetValueOrDefault(calibrationKey, 1d), result.Bytes, estimatedAtStop);
            }
            _viewModel.EstimatedBytes = result.Bytes;
            _lastOutputPath = result.Path;
            _lastOutputBytes = result.Bytes;
            _viewModel.StatusText = AppStrings.Format(AppStrings.SavedSizeOpenFormat, result.Bytes / 1_000_000d);
            _viewModel.NoticeText = string.Empty;
            _lastOutputInterruptionNotice = recordedSession.StopReason == CaptureStopReason.Completed ? null
                : AppStrings.Format(AppStrings.PartialSavedFormat, result.Duration.TotalSeconds, recordedSession.InterruptionDetail);
            if (_lastOutputInterruptionNotice is not null) ShowNotice(_lastOutputInterruptionNotice);
            try { CleanupSession(); }
            catch (Exception cleanupError) { Trace.TraceError("Completed session cleanup failed: {0}", cleanupError); }
            _operationCancellation?.Dispose();
            _operationCancellation = null;
            completed = true;
        }
        catch (OperationCanceledException)
        {
            await AbortCurrentOperationAsync();
            ReturnToSelecting();
        }
        catch (Exception exception)
        {
            if (_pendingRecording is not null && _toolchain is not null && !_closingInProgress)
            {
                try
                {
                    using var verification = CancellationTokenSource.CreateLinkedTokenSource(_operationCancellation?.Token ?? CancellationToken.None);
                    verification.CancelAfter(TimeSpan.FromSeconds(10));
                    await CaptureFileVerifier.VerifyAsync(_toolchain, _pendingRecording, verification.Token);
                    _recoveryPreserved = false;
                    try
                    {
                        _sessionStorage.PreserveRecovery(_pendingRecording, _viewModel.SelectedFormat, exception.Message, DateTimeOffset.UtcNow);
                        _recoveryPreserved = true;
                    }
                    catch (Exception retentionError) { Trace.TraceError("Recovery remains active but cannot be retained after closing: {0}", retentionError); }
                    _stateMachine.SaveFailed();
                    _viewModel.State = CaptureUiState.Recovery;
                    ShowNotice(AppStrings.Format(_recoveryPreserved ? AppStrings.RecoveryAvailableFormat : AppStrings.RecoveryRetryOnlyFormat, _sessionDirectory), exception);
                    return;
                }
                catch (Exception recoveryError) { Trace.TraceError("Cannot retain recovery: {0}", recoveryError); }
            }
            await AbortCurrentOperationAsync();
            ReturnToSelecting();
            var formatName = _viewModel.SelectedFormat == AnimationFormat.Gif ? "GIF" : "WebP";
            ShowError(AppStrings.Format(AppStrings.SaveAnimationErrorFormat, formatName), exception);
        }
        finally
        {
            _viewModel.EndEncodingProgress();
            _commandGate.Release();
        }
        if (completed && !_closingInProgress)
        {
            _stateMachine.Complete();
            _viewModel.State = CaptureUiState.Completed;
            StartCompletionTimeout();
            _ = CompleteSecondaryTasksAsync(_lastOutputPath!, generation);
        }
    }

    private async Task CompleteSecondaryTasksAsync(string path, long generation)
    {
        var settingsSave = TrySaveSettingsAsync(SaveSettingsAsync);
        await CopyRecentResultAsync(pathOnly: false, automatic: true);
        var error = await settingsSave;
        if (error is not null)
        {
            Trace.TraceError("Completed settings save failed: {0}", error);
            if (!_closingInProgress && _lastOutputPath == path && generation == _sessionGeneration.Current)
                ShowNotice(AppStrings.SaveSettingsError);
        }
    }

    private async Task CopyRecentResultAsync(bool pathOnly, bool automatic = false)
    {
        if (_closingInProgress || _viewModel.State is not (CaptureUiState.Selecting or CaptureUiState.Completed)) return;
        if (string.IsNullOrWhiteSpace(_lastOutputPath)) { ShowNotice(AppStrings.NoRecentResult); return; }
        var path = _lastOutputPath;
        var request = ++_clipboardGeneration;
        var generation = _sessionGeneration.Current;
        var sequence = SavedFileClipboard.GetSequenceNumber();
        var owner = new WindowInteropHelper(this).Handle;
        var status = await ClipboardRetryService.CopyAsync(
            () => SavedFileClipboard.TryCopy(owner, path, pathOnly, sequence),
            () => !_closingInProgress && request == _clipboardGeneration);
        if (request != _clipboardGeneration || _closingInProgress || status == ClipboardCopyStatus.Canceled) return;
        if (generation == _sessionGeneration.Current && _viewModel.State == CaptureUiState.Completed && !pathOnly)
            _viewModel.StatusText = AppStrings.Format(status == ClipboardCopyStatus.Copied
                ? AppStrings.SavedSizeCopiedOpenFormat : AppStrings.SavedSizeRetryFormat, _lastOutputBytes / 1_000_000d);
        if (status == ClipboardCopyStatus.Copied)
        {
            if (!automatic) ShowNotice(pathOnly ? AppStrings.PathCopied : AppStrings.FileCopied);
        }
        else ShowNotice(status switch
        {
            ClipboardCopyStatus.MissingFile => AppStrings.SavedFileMissing,
            ClipboardCopyStatus.Changed => AppStrings.ClipboardChanged,
            _ => AppStrings.CopySavedFileError,
        });
    }

    private void ShowNotice(string message, Exception? error = null)
    {
        if (error is not null) Trace.TraceError("{0}: {1}", message, error);
        if (!_closingInProgress)
            _viewModel.NoticeText = _viewModel.State == CaptureUiState.Completed && _lastOutputInterruptionNotice is not null && message != _lastOutputInterruptionNotice
                ? _lastOutputInterruptionNotice + Environment.NewLine + message : message;
    }

    private void OnStatisticsTick(object? sender, EventArgs e)
    {
        if (_captureSession is null) return;
        var statistics = _captureSession.Statistics;
        _viewModel.Elapsed = statistics.Elapsed;
        _viewModel.EstimatedBytes = _sizeEstimator.GetEstimate(statistics.Elapsed).Bytes;
        _viewModel.ActualFramesPerSecond = statistics.ActualFramesPerSecond;
        _viewModel.IsPerformanceWarning = statistics.IsPerformanceDegraded;
    }

    private async Task PrepareDesktopForCaptureAsync(CancellationToken cancellationToken)
    {
        UpdateVisualLayout();
        _toolbarWindow?.UpdateLayout();
        await Dispatcher.InvokeAsync(
            static () => { },
            DispatcherPriority.ContextIdle,
            cancellationToken);
        DesktopCompositionService.Flush();
        await Task.Delay(TimeSpan.FromMilliseconds(32), cancellationToken);
        DesktopCompositionService.Flush();
    }

    private async Task ObserveCaptureFailureAsync(DxgiCaptureSession session, CancellationToken cancellationToken)
    {
        var completion = session.Completion;
        if (completion is null) return;
        try
        {
            await completion.ConfigureAwait(true);
            // A verified system-interrupted recording completes with a partial session.
            // The command gate and state recheck in StopRecordingAsync serialize it with Stop/Cancel.
            if (_captureSession == session && _viewModel.State == CaptureUiState.Recording && !cancellationToken.IsCancellationRequested)
                await StopRecordingAsync();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (_captureSession != session || _viewModel.State != CaptureUiState.Recording) return;
            await _commandGate.WaitAsync(CancellationToken.None);
            try
            {
                if (_captureSession != session || _viewModel.State != CaptureUiState.Recording) return;
                await AbortCurrentOperationAsync();
                ReturnToSelecting();
                ShowError(AppStrings.CaptureStoppedError, exception);
            }
            finally { _commandGate.Release(); }
        }
    }

    private void OnOpenFolderClick(object? sender, EventArgs e)
    {
        if (Directory.Exists(_saveFolder)) Process.Start(new ProcessStartInfo(_saveFolder) { UseShellExecute = true });
    }

    private void OnCancelRequested(object? sender, EventArgs e) => _ = CancelRecordingAsync();

    private async Task CancelRecordingAsync()
    {
        if (_viewModel.State is not (CaptureUiState.Countdown or CaptureUiState.Recording or CaptureUiState.Encoding or CaptureUiState.Recovery)) return;
        var generation = _sessionGeneration.Current;
        _viewModel.EndEncodingProgress();
        _operationCancellation?.Cancel();
        await _commandGate.WaitAsync();
        try
        {
            if (generation != _sessionGeneration.Current || _viewModel.State is not (CaptureUiState.Countdown or CaptureUiState.Recording or CaptureUiState.Encoding or CaptureUiState.Recovery)) return;
            await AbortCurrentOperationAsync();
            ReturnToSelecting();
        }
        finally
        {
            _commandGate.Release();
        }
    }

    private void OnOpenResultRequested(object? sender, EventArgs e)
    {
        if (_viewModel.State is not (CaptureUiState.Selecting or CaptureUiState.Completed)) return;
        if (string.IsNullOrWhiteSpace(_lastOutputPath)) { ShowNotice(AppStrings.NoRecentResult); return; }
        if (!File.Exists(_lastOutputPath)) { ShowNotice(AppStrings.SavedFileMissing); return; }
        try
        {
            if (!File.Exists(_lastOutputPath)) throw new FileNotFoundException(AppStrings.OpenSavedFileError, _lastOutputPath);
            SavedFileLauncher.Open(_lastOutputPath);
            _completionCancellation?.Cancel();
            if (_viewModel.State == CaptureUiState.Completed) ReturnToSelecting();
        }
        catch (Exception exception)
        {
            ShowNotice(AppStrings.OpenSavedFileError, exception);
        }
    }

    private void StartCompletionTimeout()
    {
        _completionCancellation?.Cancel();
        _completionCancellation?.Dispose();
        _completionCancellation = new CancellationTokenSource();
        _ = ReturnAfterCompletionDelayAsync(_sessionGeneration.Current, _completionCancellation.Token);
    }

    private async Task ReturnAfterCompletionDelayAsync(long generation, CancellationToken cancellationToken)
    {
        try
        {
            await _sessionGeneration.AfterAsync(generation, Task.Delay(TimeSpan.FromSeconds(5), cancellationToken),
                () => { if (_viewModel.State == CaptureUiState.Completed) ReturnToSelecting(); }, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private void StartAutomaticStopTimer()
    {
        CancelAutomaticStopTimer();
        if (_recordingPreferences.AutomaticStopSeconds == 0) return;
        _automaticStopCancellation = new CancellationTokenSource();
        _ = StopAfterConfiguredDurationAsync(
            TimeSpan.FromSeconds(_recordingPreferences.AutomaticStopSeconds),
            _sessionGeneration.Current,
            _automaticStopCancellation.Token);
    }

    private async Task StopAfterConfiguredDurationAsync(TimeSpan duration, long generation, CancellationToken cancellationToken)
    {
        try
        {
            await WaitForAutomaticStopAsync(duration,
                () => generation == _sessionGeneration.Current ? StopRecordingAsync() : Task.CompletedTask, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    internal static async Task WaitForAutomaticStopAsync(TimeSpan duration, Func<Task> stopRecording, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(stopRecording);
        await Task.Delay(duration, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        await stopRecording();
    }

    private void CancelAutomaticStopTimer()
    {
        var cancellation = _automaticStopCancellation;
        _automaticStopCancellation = null;
        if (cancellation is null) return;
        cancellation.Cancel();
        cancellation.Dispose();
    }

    private void OnIncludeCursorRequested(bool includeCursor) =>
        _ = UpdateRecordingPreferencesAsync(_recordingPreferences with { IncludeCursor = includeCursor });

    private void OnStartDelayRequested(int seconds) =>
        _ = UpdateRecordingPreferencesAsync(_recordingPreferences with { StartDelaySeconds = seconds });

    private void OnAutomaticStopRequested(int seconds) =>
        _ = UpdateRecordingPreferencesAsync(_recordingPreferences with { AutomaticStopSeconds = seconds });

    private void OnGlobalHotKeyRequested(GlobalHotKeyPreset preset) =>
        _ = UpdateRecordingPreferencesAsync(_recordingPreferences with { GlobalHotKey = preset });

    private async Task UpdateRecordingPreferencesAsync(RecordingPreferences requested)
    {
        if (_viewModel.State != CaptureUiState.Selecting)
        {
            _toolbarWindow?.SetRecordingPreferences(_recordingPreferences);
            return;
        }

        requested = requested.Validate();
        var previous = _recordingPreferences;
        var hotKeyChanged = previous.GlobalHotKey != requested.GlobalHotKey;
        if (hotKeyChanged && _globalHotKeys?.TrySetToggle(requested.GlobalHotKey) != true)
        {
            _toolbarWindow?.SetRecordingPreferences(previous);
            ShowHotKeyUnavailable(GetHotKeyDisplayName(requested.GlobalHotKey));
            return;
        }

        _recordingPreferences = requested;
        _toolbarWindow?.SetRecordingPreferences(requested);
        try
        {
            await SaveSettingsAsync();
        }
        catch (Exception exception)
        {
            // Keep the successfully registered runtime choice; shutdown can retry persistence.
            ShowNotice(AppStrings.SaveSettingsError, exception);
        }
    }

    private void InitializeGlobalHotKeys()
    {
        _globalHotKeys = new GlobalHotKeyService(new WindowInteropHelper(this).Handle);
        _globalHotKeys.Pressed += OnGlobalHotKeyPressed;
        var savedPreset = _recordingPreferences.GlobalHotKey;
        var notices = new List<string>();
        if (!_globalHotKeys.TryRestoreToggle(savedPreset))
        {
            notices.Add(AppStrings.Format(AppStrings.HotKeyUnavailableFormat,
                GetHotKeyDisplayName(savedPreset == GlobalHotKeyPreset.F12 ? GlobalHotKeyPreset.ControlShiftR : savedPreset)));
        }
        else if (savedPreset == GlobalHotKeyPreset.F12) notices.Add(AppStrings.HotKeyMigrated);
        _recordingPreferences = _recordingPreferences with { GlobalHotKey = _globalHotKeys.TogglePreset };
        _toolbarWindow?.SetRecordingPreferences(_recordingPreferences);
        if (savedPreset != _recordingPreferences.GlobalHotKey) _ = SaveCommittedSettingsAsync();

        if (!_globalHotKeys.TryRegisterCancel())
        {
            notices.Add(AppStrings.Format(AppStrings.HotKeyUnavailableFormat, "Ctrl+Shift+F11"));
        }
        if (notices.Count > 0) ShowNotice(string.Join(" ", notices));
    }

    private void OnGlobalHotKeyPressed(GlobalHotKeyAction action)
    {
        switch (ResolveHotKeyCommand(action, _viewModel.State))
        {
            case RecordingCommand.Start:
                _ = StartRecordingAsync();
                break;
            case RecordingCommand.Stop:
                _ = StopRecordingAsync();
                break;
            case RecordingCommand.Cancel:
                _ = CancelRecordingAsync();
                break;
        }
    }

    internal static RecordingCommand ResolveHotKeyCommand(GlobalHotKeyAction action, CaptureUiState state) =>
        RecordingCommandResolver.Resolve(action == GlobalHotKeyAction.CancelRecording, state);

    private void ShowHotKeyUnavailable(string hotKey)
    {
        ShowNotice(AppStrings.Format(AppStrings.HotKeyUnavailableFormat, hotKey));
    }

    private static string GetHotKeyDisplayName(GlobalHotKeyPreset preset) => preset switch
    {
        GlobalHotKeyPreset.Disabled => AppStrings.HotKeyDisabled,
        GlobalHotKeyPreset.F12 => "F12",
        GlobalHotKeyPreset.AltF9 => "Alt+F9",
        GlobalHotKeyPreset.ControlShiftR => "Ctrl+Shift+R",
        _ => preset.ToString(),
    };

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (TryHandleCopyKey(e)) return;
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        _ = CancelRecordingAsync();
    }

    private bool TryHandleCopyKey(KeyEventArgs e)
    {
        if (!ShouldCopyRecentResult(_viewModel.State, IsKeyboardFocusWithin || _toolbarWindow?.IsKeyboardFocusWithin == true,
            IsEditingControl(Keyboard.FocusedElement as DependencyObject), e.Key, Keyboard.Modifiers)) return false;
        e.Handled = true;
        if (!e.IsRepeat) _ = CopyRecentResultAsync((Keyboard.Modifiers & ModifierKeys.Shift) != 0);
        return true;
    }

    internal static bool ShouldCopyRecentResult(CaptureUiState state, bool focused, bool editing, Key key, ModifierKeys modifiers) =>
        focused && !editing && state is CaptureUiState.Selecting or CaptureUiState.Completed && key == Key.C &&
        modifiers is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift);

    private static bool IsEditingControl(DependencyObject? source)
    {
        for (var current = source; current is not null; current = System.Windows.Media.VisualTreeHelper.GetParent(current))
            if (current is TextBoxBase or PasswordBox or ComboBox { IsEditable: true }) return true;
        return false;
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        if (_closingInProgress) return;
        _closingInProgress = true;
        IsEnabled = false;
        ++_clipboardGeneration;
        _settingsDebounce?.Cancel();
        CancelAutomaticStopTimer();
        _globalHotKeys?.Dispose();
        _globalHotKeys = null;
        _completionCancellation?.Cancel();
        _toolbarWindow?.Close();
        _toolbarWindow = null;
        _operationCancellation?.Cancel();
        await _commandGate.WaitAsync();
        try
        {
            if (_viewModel.State == CaptureUiState.Recovery && _recoveryPreserved)
            {
                _sessionLease?.Dispose();
                _sessionLease = null;
                _sessionDirectory = null; // Leave the bounded, expiring recovery record on explicit window close.
                _pendingRecording = null;
                _sessionStorage.CleanupOrphans(DateTimeOffset.UtcNow);
            }
            await AbortCurrentOperationAsync();
        }
        catch (Exception exception)
        {
            Trace.TraceError("Capture cleanup failed: {0}", exception);
        }
        finally
        {
            _commandGate.Release();
        }
        var settingsError = await TrySaveSettingsAsync(SaveSettingsAsync);
        if (settingsError is not null) Trace.TraceError("Settings save on exit failed: {0}", settingsError);
        _allowClose = true;
        Close();
    }

    private async Task SaveSettingsAsync()
    {
        if (_settingsStore is null) return;
        var captureSettings = _viewModel.Settings;
        if (_isFullScreen)
        {
            captureSettings = captureSettings with
            {
                OutputPreset = _customPreset,
                PresetUserSelected = _customPresetUserSelected,
            };
        }

        await _settingsStore.SaveAsync(new AppSettings
        {
            Capture = captureSettings,
            Recording = _recordingPreferences,
            SaveFolder = _saveFolder,
            LastCustomRegionSize = (_customRegion ?? _viewModel.Region).Size,
            LastCustomRegion = _monitor is null ? null : RegionRestoreService.Remember(
                _monitor.PersistentId, _monitor.Bounds, _customRegion ?? _viewModel.Region),
            CalibrationRatios = new Dictionary<string, double>(_calibrationRatios),
        });
    }

    internal static async Task<Exception?> TrySaveSettingsAsync(Func<Task> saveSettings)
    {
        ArgumentNullException.ThrowIfNull(saveSettings);
        try
        {
            await saveSettings();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    internal static Exception? TryCopySavedFile(string path, Action<string> copyFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(copyFile);
        try
        {
            copyFile(path);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private async Task AbortCurrentOperationAsync()
    {
        CancelAutomaticStopTimer();
        _statisticsTimer.Stop();
        _operationCancellation?.Cancel();
        if (_captureSession is not null)
        {
            await _captureSession.DisposeAsync();
            _captureSession = null;
        }

        if (_sampleEstimator is not null)
        {
            await _sampleEstimator.DisposeAsync();
            _sampleEstimator = null;
        }

        CleanupSession();
        _operationCancellation?.Dispose();
        _operationCancellation = null;
    }

    private void CleanupSession()
    {
        _pendingRecording = null;
        _recoveryPreserved = false;
        if (_sessionDirectory is null) return;
        _sessionLease?.Dispose();
        _sessionLease = null;
        _sessionStorage.CleanupSession(_sessionDirectory);
        _sessionDirectory = null;
    }

    private void ReturnToSelecting()
    {
        var generation = _sessionGeneration.Advance();
        CancelAutomaticStopTimer();
        if (_stateMachine.State != CaptureUiState.Selecting) _stateMachine.ReturnToSelecting();
        _deferSelectingToolbarPlacement = true;
        _viewModel.State = CaptureUiState.Selecting;
        _viewModel.CountdownSeconds = 0;
        _viewModel.IsPerformanceWarning = false;
        _operationCancellation?.Dispose();
        _operationCancellation = null;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (generation != _sessionGeneration.Current) return;
            if (_viewModel.State != CaptureUiState.Selecting)
            {
                _deferSelectingToolbarPlacement = false;
                return;
            }

            _toolbarWindow?.UpdateLayout();
            _toolbarSelectingOrigin = null;
            _deferSelectingToolbarPlacement = false;
            UpdateVisualLayout();
        });
    }

    private string GetCalibrationKey() => $"{_viewModel.SelectedFormat}:{_viewModel.SelectedPreset}";

    private bool PromptForSaveFolder()
    {
        var initialDirectory = Directory.Exists(_saveFolder)
            ? _saveFolder
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SimpleCapGIF");
        var dialog = new OpenFolderDialog
        {
            Title = AppStrings.FolderDialogTitle,
            InitialDirectory = initialDirectory,
        };
        if (dialog.ShowDialog(this) != true) return false;
        _saveFolder = dialog.FolderName;
        return true;
    }

    private void OnSelectedPresetChanged()
    {
        if (_suppressPresetResponse || _monitor is null) return;
        var selected = _viewModel.SelectedPreset;
        if (selected == OutputPreset.Original)
        {
            _acceptedPreset = selected;
            _acceptedPresetUserSelected = _viewModel.Settings.PresetUserSelected;
            _ = SaveCommittedSettingsAsync();
            return;
        }

        if (!PresetRegionService.TryCreateRegion(_viewModel.Region, _monitor.Bounds, selected, out var region))
        {
            _suppressPresetResponse = true;
            _viewModel.SetPresetProgrammatically(_acceptedPreset, _acceptedPresetUserSelected);
            _suppressPresetResponse = false;
            MessageBox.Show(
                AppStrings.ResolutionTooLarge,
                AppStrings.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        _isFullScreen = false;
        _toolbarWindow?.SetFullScreenState(false);
        _viewModel.Region = region;
        _customRegion = region;
        _customPreset = selected;
        _customPresetUserSelected = _viewModel.Settings.PresetUserSelected;
        _acceptedPreset = selected;
        _acceptedPresetUserSelected = _viewModel.Settings.PresetUserSelected;
        _ = SaveCommittedSettingsAsync();
    }

    private void SetAcceptedPreset(OutputPreset preset, bool userSelected)
    {
        _suppressPresetResponse = true;
        _viewModel.SetPresetProgrammatically(preset, userSelected);
        _suppressPresetResponse = false;
        _acceptedPreset = preset;
        _acceptedPresetUserSelected = userSelected;
    }

    private void CreateToolbarWindow()
    {
        _toolbarWindow = new ToolbarWindow
        {
            Owner = this,
            DataContext = _viewModel,
        };
        _toolbarWindow.SizeChanged += (_, _) => UpdateVisualLayout();
        _toolbarWindow.FullScreenRequested += OnToggleFullScreenClick;
        _toolbarWindow.FolderRequested += OnChooseFolderClick;
        _toolbarWindow.RecordRequested += OnRecordClick;
        _toolbarWindow.StopRequested += OnStopClick;
        _toolbarWindow.RetrySaveRequested += (_, _) => _ = StopRecordingAsync(retry: true);
        _toolbarWindow.CancelRequested += OnCancelRequested;
        _toolbarWindow.OpenResultRequested += OnOpenResultRequested;
        _toolbarWindow.CopyResultRequested += (_, _) => _ = CopyRecentResultAsync(pathOnly: false);
        _toolbarWindow.CopyPathRequested += (_, _) => _ = CopyRecentResultAsync(pathOnly: true);
        _toolbarWindow.CopyKeyRequested += TryHandleCopyKey;
        _toolbarWindow.OpenFolderRequested += OnOpenFolderClick;
        _toolbarWindow.IncludeCursorRequested += OnIncludeCursorRequested;
        _toolbarWindow.StartDelayRequested += OnStartDelayRequested;
        _toolbarWindow.AutomaticStopRequested += OnAutomaticStopRequested;
        _toolbarWindow.GlobalHotKeyRequested += OnGlobalHotKeyRequested;
        _toolbarWindow.ExitRequested += OnExitRequested;
        _toolbarWindow.CaptureExclusionFailed += exception => _captureExclusionError = exception;
        _toolbarWindow.SetRecordingPreferences(_recordingPreferences);
        _toolbarWindow.Show();
        if (_captureExclusionError is not null) throw _captureExclusionError;
    }

    private void OnExitRequested(object? sender, EventArgs e) => Close();

    private void SetActiveMonitor(MonitorDescriptor monitor)
    {
        _monitor = monitor;
        _toolbarSelectingOrigin = null;
        _isFullScreen = false;
        _toolbarWindow?.SetFullScreenState(false);
        PositionBorderWindow();
    }

    private void PositionBorderWindow()
    {
        if (_monitor is null) return;
        OverlayWindowService.SetPhysicalBounds(new WindowInteropHelper(this).Handle, _monitor.Bounds);
    }

    private void UpdateVisualLayout()
    {
        UpdateOverlayInputMode();
        if (_monitor is null || !IsLoaded) return;
        var localX = (_viewModel.Region.X - _monitor.Bounds.X) / _monitor.ScaleX;
        var localY = (_viewModel.Region.Y - _monitor.Bounds.Y) / _monitor.ScaleY;
        var width = _viewModel.Region.Width / _monitor.ScaleX;
        var height = _viewModel.Region.Height / _monitor.ScaleY;
        Canvas.SetLeft(SelectionBorder, localX);
        Canvas.SetTop(SelectionBorder, localY);
        SelectionBorder.Width = width;
        SelectionBorder.Height = height;
        SelectionBorder.BorderBrush = _viewModel.State == CaptureUiState.Recording
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(235, 48, 58))
            : (System.Windows.Media.Brush)FindResource("AccentBrush");
        SelectionBorderHighlight.Visibility = _viewModel.State is CaptureUiState.Selecting or CaptureUiState.Countdown
            ? Visibility.Visible
            : Visibility.Collapsed;

        var handlesVisible = _viewModel.State == CaptureUiState.Selecting && !_isFullScreen ? Visibility.Visible : Visibility.Collapsed;
        PositionHandle(TopLeftHandle, localX, localY, handlesVisible);
        PositionHandle(TopHandle, localX + (width / 2), localY, handlesVisible);
        PositionHandle(TopRightHandle, localX + width, localY, handlesVisible);
        PositionHandle(RightHandle, localX + width, localY + (height / 2), handlesVisible);
        PositionHandle(BottomRightHandle, localX + width, localY + height, handlesVisible);
        PositionHandle(BottomHandle, localX + (width / 2), localY + height, handlesVisible);
        PositionHandle(BottomLeftHandle, localX, localY + height, handlesVisible);
        PositionHandle(LeftHandle, localX, localY + (height / 2), handlesVisible);
        MoveThumb.IsEnabled = handlesVisible == Visibility.Visible;

        RegionLabelBorder.Visibility = _viewModel.State == CaptureUiState.Selecting ? Visibility.Visible : Visibility.Collapsed;
        RegionLabelBorder.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(RegionLabelBorder, localX + 8);
        Canvas.SetTop(RegionLabelBorder, Math.Max(0, localY - RegionLabelBorder.DesiredSize.Height - 6));

        Canvas.SetLeft(CountdownBorder, localX + ((width - CountdownBorder.Width) / 2));
        Canvas.SetTop(CountdownBorder, localY + ((height - CountdownBorder.Height) / 2));

        if (_toolbarWindow is null || _deferSelectingToolbarPlacement && _viewModel.State == CaptureUiState.Selecting) return;
        var toolbarPixels = _toolbarWindow.MeasurePhysicalSize(_monitor.ScaleX, _monitor.ScaleY);
        PixelPoint toolbarPoint;
        if (_viewModel.State == CaptureUiState.Selecting || _toolbarSelectingOrigin is null)
        {
            toolbarPoint = _placementService.Calculate(_viewModel.Region, _monitor.Bounds, _monitor.WorkArea, toolbarPixels, _viewModel.State);
            if (_viewModel.State == CaptureUiState.Selecting) _toolbarSelectingOrigin = toolbarPoint;
        }
        else
        {
            toolbarPoint = new PixelRect(
                _toolbarSelectingOrigin.Value.X,
                _toolbarSelectingOrigin.Value.Y,
                toolbarPixels.Width,
                toolbarPixels.Height).ClampInside(_monitor.Bounds).Location;
        }

        OverlayWindowService.SetPhysicalBounds(
            new WindowInteropHelper(_toolbarWindow).Handle,
            new PixelRect(toolbarPoint.X, toolbarPoint.Y, toolbarPixels.Width, toolbarPixels.Height));
    }

    private void UpdateOverlayInputMode()
    {
        var windowHandle = new WindowInteropHelper(this).Handle;
        if (windowHandle == 0) return;
        OverlayWindowService.SetClickThrough(
            windowHandle,
            ShouldOverlayPassThroughInput(_viewModel.State, _isFullScreen));
    }

    internal static bool ShouldOverlayPassThroughInput(CaptureUiState state, bool isFullScreen) =>
        isFullScreen || state != CaptureUiState.Selecting;

    private static void PositionHandle(FrameworkElement handle, double centerX, double centerY, Visibility visibility)
    {
        handle.Visibility = visibility;
        Canvas.SetLeft(handle, centerX - (handle.Width / 2));
        Canvas.SetTop(handle, centerY - (handle.Height / 2));
    }

    private static void ShowError(string message, Exception exception) =>
        MessageBox.Show($"{message}\n\n{exception.Message}", AppStrings.ErrorDialogTitle, MessageBoxButton.OK, MessageBoxImage.Error);
}
