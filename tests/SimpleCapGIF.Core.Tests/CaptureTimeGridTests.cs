using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.Core.Tests;

public sealed class CaptureTimeGridTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(8000, 80)]
    public void StopExcludesSlotsAtAndAfterBoundary(int milliseconds, long expected)
    {
        Assert.Equal(expected, CaptureTimeGrid.FramesBeforeStop(TimeSpan.FromMilliseconds(milliseconds), 10));
    }

    [Fact]
    public void IrregularAcquisitionsHoldPreviousIdsWithoutStretchingEarlierEvents()
    {
        int[] acquiredAt = [0, 100, 350, 400, 720, 800];
        var outputIds = new List<int>();
        foreach (var milliseconds in acquiredAt)
        {
            var repeats = CaptureTimeGrid.RepeatsBeforeCurrent(TimeSpan.FromMilliseconds(milliseconds), outputIds.Count, 10);
            for (var repeat = 0; repeat < repeats; repeat++) outputIds.Add(outputIds[^1]);
            outputIds.Add(milliseconds);
        }
        int[] expected = [0, 100, 100, 350, 400, 400, 400, 720, 800];
        Assert.Equal(expected, outputIds);
        Assert.Equal(TimeSpan.FromMilliseconds(700), CaptureTimeGrid.FrameTime(7, 10));
    }

    [Fact]
    public void ProlongedStallCannotCreateUnlimitedCatchUp()
    {
        Assert.Throws<SimpleCapGIF.Core.Models.CaptureFailureException>(() => CaptureTimeGrid.RepeatsBeforeCurrent(TimeSpan.FromSeconds(3), 1, 30));
        Assert.Equal(15, CaptureTimeGrid.RepeatsBeforeCurrent(TimeSpan.FromSeconds(1), 15, 30));
    }
}
