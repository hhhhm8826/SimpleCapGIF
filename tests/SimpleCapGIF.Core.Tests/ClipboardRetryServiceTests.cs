using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.Core.Tests;

public sealed class ClipboardRetryServiceTests
{
    [Fact]
    public async Task BusyClipboardRetriesTwiceThenSucceeds()
    {
        var calls = 0;
        var waits = 0;
        var result = await ClipboardRetryService.CopyAsync(
            () => ++calls == 3 ? ClipboardCopyStatus.Copied : ClipboardCopyStatus.Busy,
            () => true, () => { waits++; return Task.CompletedTask; });
        Assert.Equal(ClipboardCopyStatus.Copied, result);
        Assert.Equal(3, calls);
        Assert.Equal(2, waits);
    }

    [Fact]
    public async Task LockedClipboardStopsAfterThreeAttempts()
    {
        var calls = 0;
        Assert.Equal(ClipboardCopyStatus.Failed, await ClipboardRetryService.CopyAsync(
            () => { calls++; return ClipboardCopyStatus.Busy; }, () => true, () => Task.CompletedTask));
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task NewClipboardContentDuringDelayIsNotOverwritten()
    {
        var changed = false;
        var attempts = 0;
        var result = await ClipboardRetryService.CopyAsync(() =>
        {
            attempts++;
            if (changed) return ClipboardCopyStatus.Changed;
            return ClipboardCopyStatus.Busy;
        }, () => true, () => { changed = true; return Task.CompletedTask; });
        Assert.Equal(ClipboardCopyStatus.Changed, result);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task NewRequestInvalidatesOldRetry()
    {
        var current = true;
        var calls = 0;
        Assert.Equal(ClipboardCopyStatus.Canceled, await ClipboardRetryService.CopyAsync(
            () => { calls++; return ClipboardCopyStatus.Busy; }, () => current,
            () => { current = false; return Task.CompletedTask; }));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task DeletedFileHasDistinctResult() =>
        Assert.Equal(ClipboardCopyStatus.MissingFile, await ClipboardRetryService.CopyAsync(
            () => throw new FileNotFoundException(), () => true));
}
