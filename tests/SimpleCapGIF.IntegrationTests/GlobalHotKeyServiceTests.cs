using SimpleCapGIF.Core.Services;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Interop;
using SimpleCapGIF.App;

namespace SimpleCapGIF.IntegrationTests;

public sealed class GlobalHotKeyServiceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LegacyF12AttemptsOnlyControlShiftRAndKeepsActualRegistrationState(bool accepted)
    {
        var keys = new List<uint>();
        using var service = new GlobalHotKeyService((_, _, modifiers, key) =>
        {
            Assert.Equal(GlobalHotKeyService.ModControl | GlobalHotKeyService.ModShift | GlobalHotKeyService.ModNoRepeat, modifiers);
            keys.Add(key);
            return accepted;
        }, (_, _) => true);
        Assert.Equal(accepted, service.TryRestoreToggle(GlobalHotKeyPreset.F12));
        Assert.Equal(new[] { GlobalHotKeyService.VirtualKeyR }, keys);
        Assert.Equal(accepted ? GlobalHotKeyPreset.ControlShiftR : GlobalHotKeyPreset.Disabled, service.TogglePreset);
        Assert.False(service.TrySetToggle(GlobalHotKeyPreset.F12));
        Assert.Single(keys);
        Assert.Throws<ArgumentOutOfRangeException>(() => GlobalHotKeyService.GetBinding(GlobalHotKeyPreset.F12));
    }

    [Theory]
    [InlineData(GlobalHotKeyPreset.AltF9)]
    [InlineData(GlobalHotKeyPreset.ControlShiftR)]
    [InlineData(GlobalHotKeyPreset.Disabled)]
    public void ValidLegacyChoiceIsPreserved(GlobalHotKeyPreset preset)
    {
        using var service = new GlobalHotKeyService((_, _, _, _) => true, (_, _) => true);
        Assert.True(service.TryRestoreToggle(preset));
        Assert.Equal(preset, service.TogglePreset);
    }

    [Fact]
    public void FailedReplacementKeepsOldRegistrationAndSuccessRegistersBeforeUnregistering()
    {
        var events = new List<string>();
        var allow = true;
        using var service = new GlobalHotKeyService((_, _, _, _) => { events.Add("register"); return allow; },
            (_, _) => { events.Add("unregister"); return true; });
        Assert.True(service.TrySetToggle(GlobalHotKeyPreset.AltF9));
        allow = false;
        events.Clear();
        Assert.False(service.TrySetToggle(GlobalHotKeyPreset.ControlShiftR));
        Assert.Equal(GlobalHotKeyPreset.AltF9, service.TogglePreset);
        Assert.Equal(["register"], events);
        allow = true;
        events.Clear();
        Assert.True(service.TrySetToggle(GlobalHotKeyPreset.ControlShiftR));
        Assert.Equal(["register", "unregister"], events);
        Assert.Equal(GlobalHotKeyPreset.ControlShiftR, service.TogglePreset);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancelUsesF11AndReflectsRegistrationResult(bool accepted)
    {
        using var service = new GlobalHotKeyService((_, _, modifiers, key) =>
        {
            Assert.Equal(GlobalHotKeyService.VirtualKeyF11, key);
            Assert.Equal(GlobalHotKeyService.ModControl | GlobalHotKeyService.ModShift | GlobalHotKeyService.ModNoRepeat, modifiers);
            return accepted;
        }, (_, _) => true);
        Assert.Equal(accepted, service.TryRegisterCancel());
        Assert.Equal(accepted, service.IsCancelRegistered);
    }

    [Theory]
    [InlineData(GlobalHotKeyPreset.AltF9, GlobalHotKeyService.ModAlt, GlobalHotKeyService.VirtualKeyF9)]
    [InlineData(GlobalHotKeyPreset.ControlShiftR, GlobalHotKeyService.ModControl | GlobalHotKeyService.ModShift, GlobalHotKeyService.VirtualKeyR)]
    public void PresetsMapToExpectedWindowsKeys(GlobalHotKeyPreset preset, uint modifiers, uint virtualKey)
    {
        var binding = GlobalHotKeyService.GetBinding(preset);

        Assert.Equal(modifiers, binding.Modifiers);
        Assert.Equal(virtualKey, binding.VirtualKey);
        Assert.NotEqual(0u, GlobalHotKeyService.ModNoRepeat);
    }

    [Fact]
    public void DisabledPresetHasNoWindowsKeyBinding() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => GlobalHotKeyService.GetBinding(GlobalHotKeyPreset.Disabled));

    [Theory]
    [InlineData(GlobalHotKeyAction.ToggleRecording, CaptureUiState.Selecting, (int)RecordingCommand.Start)]
    [InlineData(GlobalHotKeyAction.ToggleRecording, CaptureUiState.Countdown, (int)RecordingCommand.Cancel)]
    [InlineData(GlobalHotKeyAction.ToggleRecording, CaptureUiState.Recording, (int)RecordingCommand.Stop)]
    [InlineData(GlobalHotKeyAction.ToggleRecording, CaptureUiState.Encoding, (int)RecordingCommand.None)]
    [InlineData(GlobalHotKeyAction.ToggleRecording, CaptureUiState.Completed, (int)RecordingCommand.Start)]
    [InlineData(GlobalHotKeyAction.CancelRecording, CaptureUiState.Selecting, (int)RecordingCommand.None)]
    [InlineData(GlobalHotKeyAction.CancelRecording, CaptureUiState.Countdown, (int)RecordingCommand.Cancel)]
    [InlineData(GlobalHotKeyAction.CancelRecording, CaptureUiState.Recording, (int)RecordingCommand.Cancel)]
    [InlineData(GlobalHotKeyAction.CancelRecording, CaptureUiState.Encoding, (int)RecordingCommand.Cancel)]
    public void HotKeysRouteOnlyInSupportedStates(
        GlobalHotKeyAction action,
        CaptureUiState state,
        int expected) =>
        Assert.Equal((RecordingCommand)expected, MainWindow.ResolveHotKeyCommand(action, state));
}
