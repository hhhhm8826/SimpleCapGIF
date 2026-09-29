using SimpleCapGIF.App.ViewModels;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;
using SimpleCapGIF.Localization;

namespace SimpleCapGIF.IntegrationTests;

public sealed class EncodingProgressTests
{
    [Fact]
    public void QueuedCallbacksCannotOverwriteCancellationRetryOrCompletion()
    {
        var viewModel = new MainWindowViewModel { State = CaptureUiState.Encoding };
        var first = viewModel.BeginEncodingProgress();
        viewModel.ReportEncodingProgress(first, new EncodeProgress(0, AppStrings.Converting));
        Assert.Equal(AppStrings.Converting, viewModel.EncodingStatus);
        viewModel.EndEncodingProgress();
        viewModel.ReportEncodingProgress(first, new EncodeProgress(0.9, AppStrings.Verifying));
        Assert.Equal(AppStrings.Converting, viewModel.EncodingStatus);
        var retry = viewModel.BeginEncodingProgress();
        viewModel.ReportEncodingProgress(first, new EncodeProgress(0.9, AppStrings.Verifying));
        Assert.Equal(AppStrings.Saving, viewModel.EncodingStatus);
        viewModel.ReportEncodingProgress(retry, new EncodeProgress(0.9, AppStrings.Verifying));
        Assert.Equal(AppStrings.Verifying, viewModel.EncodingStatus);
        viewModel.ReportEncodingProgress(retry, new EncodeProgress(1, AppStrings.Saved));
        Assert.Equal(AppStrings.Verifying, viewModel.EncodingStatus);
        viewModel.State = CaptureUiState.Completed;
        viewModel.ReportEncodingProgress(retry, new EncodeProgress(0, AppStrings.Converting));
        Assert.Equal(AppStrings.Verifying, viewModel.EncodingStatus);
    }

    [Fact]
    public void EncodingAcceptsExplicitCancelButCannotQueueAnotherRecording()
    {
        Assert.Equal(RecordingCommand.Cancel, RecordingCommandResolver.Resolve(true, CaptureUiState.Encoding));
        Assert.Equal(RecordingCommand.None, RecordingCommandResolver.Resolve(false, CaptureUiState.Encoding));
    }
}
