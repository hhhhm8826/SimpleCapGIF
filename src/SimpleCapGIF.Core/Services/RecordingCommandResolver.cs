using SimpleCapGIF.Core.Models;

namespace SimpleCapGIF.Core.Services;

public enum RecordingCommand
{
    None,
    Start,
    Stop,
    Cancel,
}

public static class RecordingCommandResolver
{
    public static RecordingCommand Resolve(bool cancel, CaptureUiState state)
    {
        if (cancel)
        {
            return state is CaptureUiState.Countdown or CaptureUiState.Recording or CaptureUiState.Encoding or CaptureUiState.Recovery
                ? RecordingCommand.Cancel : RecordingCommand.None;
        }

        return state switch
        {
            CaptureUiState.Selecting or CaptureUiState.Completed => RecordingCommand.Start,
            CaptureUiState.Countdown => RecordingCommand.Cancel,
            CaptureUiState.Recording => RecordingCommand.Stop,
            _ => RecordingCommand.None,
        };
    }
}
