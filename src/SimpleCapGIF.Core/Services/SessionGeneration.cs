namespace SimpleCapGIF.Core.Services;

// Owned by the UI dispatcher. Callbacks must check the generation again on that dispatcher.
public sealed class SessionGeneration
{
    public long Current { get; private set; }
    public long Advance() => ++Current;

    public async Task AfterAsync(long generation, Task delay, Action action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delay);
        ArgumentNullException.ThrowIfNull(action);
        await delay;
        if (!cancellationToken.IsCancellationRequested && generation == Current) action();
    }
}
