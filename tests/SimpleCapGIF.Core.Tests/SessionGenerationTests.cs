using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.Core.Tests;

public sealed class SessionGenerationTests
{
    [Fact]
    public async Task TwentyStaleTimersCannotReturnLaterCompletedSessionsToSelecting()
    {
        var sessions = new SessionGeneration();
        var callbacks = 0;
        var delays = new List<TaskCompletionSource>();
        var timers = new List<Task>();
        for (var i = 0; i < 20; i++)
        {
            var delay = new TaskCompletionSource();
            delays.Add(delay);
            timers.Add(sessions.AfterAsync(sessions.Advance(), delay.Task, () => callbacks++, CancellationToken.None));
        }
        foreach (var delay in delays) delay.SetResult();
        await Task.WhenAll(timers);
        Assert.Equal(1, callbacks);
    }

    [Fact]
    public async Task CancellationAtDelayCompletionSuppressesCallback()
    {
        var sessions = new SessionGeneration();
        using var cancellation = new CancellationTokenSource();
        var delay = new TaskCompletionSource();
        var called = false;
        var pending = sessions.AfterAsync(sessions.Current, delay.Task, () => called = true, cancellation.Token);
        cancellation.Cancel();
        delay.SetResult();
        await pending;
        Assert.False(called);
    }
}
