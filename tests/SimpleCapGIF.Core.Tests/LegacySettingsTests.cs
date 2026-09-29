using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.Core.Tests;

public sealed class LegacySettingsTests
{
    [Fact]
    public async Task DefaultFixtureUsesOriginalDefaults()
    {
        var settings = await Load("defaults");
        Assert.Equal(CaptureSettings.Default, settings.Capture);
        Assert.Equal(RecordingPreferences.Default, settings.Recording);
        Assert.Equal(new PixelSize(800, 450), settings.LastCustomRegionSize);
    }

    [Theory]
    [InlineData("Gif", GlobalHotKeyPreset.AltF9)]
    [InlineData("Gif", GlobalHotKeyPreset.ControlShiftR)]
    [InlineData("Gif", GlobalHotKeyPreset.F12)]
    [InlineData("Gif", GlobalHotKeyPreset.Disabled)]
    [InlineData("WebP", GlobalHotKeyPreset.AltF9)]
    [InlineData("WebP", GlobalHotKeyPreset.ControlShiftR)]
    [InlineData("WebP", GlobalHotKeyPreset.F12)]
    [InlineData("WebP", GlobalHotKeyPreset.Disabled)]
    public async Task Version030SelectionsSurviveLoading(string format, GlobalHotKeyPreset hotKey)
    {
        var settings = await Load($"{format}-{hotKey}");
        Assert.Equal(Enum.Parse<AnimationFormat>(format), settings.Capture.Format);
        Assert.Equal(OutputPreset.P960x540, settings.Capture.OutputPreset);
        Assert.Equal(20, settings.Capture.FramesPerSecond);
        Assert.True(settings.Capture.FpsUserSelected);
        Assert.Equal(hotKey, settings.Recording.GlobalHotKey);
        Assert.False(settings.Recording.IncludeCursor);
        Assert.Equal(3, settings.Recording.StartDelaySeconds);
        Assert.Equal(15, settings.Recording.AutomaticStopSeconds);
        Assert.Equal(@"C:\captures", settings.SaveFolder);
        Assert.Equal(new PixelSize(960, 540), settings.LastCustomRegionSize);
        Assert.Equal(1.15, settings.CalibrationRatios["WebP:P960x540"]);
    }

    private static Task<AppSettings> Load(string name) => new JsonSettingsStore(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "v0.3.0", name + ".json")).LoadAsync();

    [Theory]
    [InlineData(CaptureUiState.Selecting, RecordingCommand.Start)]
    [InlineData(CaptureUiState.Countdown, RecordingCommand.Cancel)]
    [InlineData(CaptureUiState.Recording, RecordingCommand.Stop)]
    [InlineData(CaptureUiState.Encoding, RecordingCommand.None)]
    [InlineData(CaptureUiState.Completed, RecordingCommand.Start)]
    public void BaselineToggleContract(CaptureUiState state, RecordingCommand expected) =>
        Assert.Equal(expected, RecordingCommandResolver.Resolve(false, state));

    [Fact]
    public void LegacySizeIsCenteredInNegativeCoordinates() =>
        Assert.Equal(new PixelRect(-1440, 270, 960, 540),
            RegionRestoreService.Center(new PixelSize(960, 540), new PixelRect(-1920, 0, 1920, 1080)));
}
