using SimpleCapGIF.Core.Services;
using SimpleCapGIF.Windows.Capture;

namespace SimpleCapGIF.IntegrationTests;

public sealed class CaptureSchedulingTests
{
    [Fact]
    public void FirstFrameOccupiesTheSessionOrigin()
    {
        Assert.Equal(TimeSpan.Zero, CaptureTimeGrid.FrameTime(0, 15));
        Assert.Equal(0, CaptureTimeGrid.RepeatsBeforeCurrent(TimeSpan.Zero, 0, 15));
    }

    [Fact]
    public void ShortStallHoldsPastSlotsRatherThanMovingEarlierEvents()
    {
        Assert.Equal(2, CaptureTimeGrid.RepeatsBeforeCurrent(TimeSpan.FromMilliseconds(350), 1, 10));
        Assert.Equal(TimeSpan.FromMilliseconds(300), CaptureTimeGrid.FrameTime(3, 10));
    }

    [Fact]
    public void ExactStopBoundaryDoesNotAddTheNextFrame()
    {
        Assert.Equal(120, CaptureTimeGrid.FramesBeforeStop(TimeSpan.FromSeconds(8), 15));
        Assert.Equal(240, CaptureTimeGrid.FramesBeforeStop(TimeSpan.FromSeconds(8), 30));
    }
    [Fact]
    public void HealthyThroughputDoesNotWarnOrStop()
    {
        var monitor = new CapturePerformanceMonitor(30);
        CapturePerformanceSnapshot snapshot = default;

        for (var second = 0; second <= 20; second++)
        {
            snapshot = monitor.Observe(TimeSpan.FromSeconds(second), second * 30L);
        }

        Assert.InRange(snapshot.ActualFramesPerSecond, 29.99, 30.01);
        Assert.False(snapshot.IsDegraded);
        Assert.False(snapshot.ShouldStop);
    }

    [Fact]
    public void ModerateSustainedFrameLossWarnsWithoutStopping()
    {
        var monitor = new CapturePerformanceMonitor(30);
        CapturePerformanceSnapshot snapshot = default;

        for (var second = 0; second <= 30; second++)
        {
            snapshot = monitor.Observe(TimeSpan.FromSeconds(second), second * 25L);
        }

        Assert.InRange(snapshot.ActualFramesPerSecond, 24.99, 25.01);
        Assert.True(snapshot.IsDegraded);
        Assert.False(snapshot.ShouldStop);
    }

    [Fact]
    public void SevereSustainedFrameLossStopsAfterTenObservedSeconds()
    {
        var monitor = new CapturePerformanceMonitor(30);
        CapturePerformanceSnapshot snapshot = default;

        for (var second = 0; second <= 17; second++)
        {
            snapshot = monitor.Observe(TimeSpan.FromSeconds(second), second * 10L);
        }

        Assert.True(snapshot.IsDegraded);
        Assert.False(snapshot.ShouldStop);

        snapshot = monitor.Observe(TimeSpan.FromSeconds(18), 180);

        Assert.True(snapshot.ShouldStop);
    }

    [Fact]
    public void ThroughputRecoveryResetsSeverePerformanceTimer()
    {
        var monitor = new CapturePerformanceMonitor(30);
        long frames = 0;
        CapturePerformanceSnapshot snapshot = default;

        for (var second = 0; second <= 14; second++)
        {
            frames = second * 10L;
            snapshot = monitor.Observe(TimeSpan.FromSeconds(second), frames);
        }

        for (var second = 15; second <= 30; second++)
        {
            frames += 30;
            snapshot = monitor.Observe(TimeSpan.FromSeconds(second), frames);
        }

        Assert.False(snapshot.IsDegraded);
        Assert.False(snapshot.ShouldStop);
    }
}
