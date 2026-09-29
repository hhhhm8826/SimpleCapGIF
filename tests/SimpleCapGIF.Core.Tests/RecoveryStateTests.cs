using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.Core.Tests;

public sealed class RecoveryStateTests
{
    [Fact]
    public void RecoveryCanRetryOrCancelButCannotStartAnotherRecording()
    {
        var state = new CaptureStateMachine();
        state.StartRecording();
        state.StartEncoding();
        state.SaveFailed();
        Assert.Equal(CaptureUiState.Recovery, state.State);
        Assert.Equal(RecordingCommand.Cancel, RecordingCommandResolver.Resolve(true, state.State));
        Assert.Equal(RecordingCommand.None, RecordingCommandResolver.Resolve(false, state.State));
        Assert.Throws<InvalidOperationException>(state.StartRecording);
        state.RetryEncoding();
        state.SaveFailed();
        state.ReturnToSelecting();
        state.StartRecording();
        state.StartEncoding();
        state.SaveFailed();
        state.RetryEncoding();
        state.Complete();
        Assert.Equal(CaptureUiState.Completed, state.State);
    }
}
