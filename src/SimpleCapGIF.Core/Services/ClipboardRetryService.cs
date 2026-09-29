namespace SimpleCapGIF.Core.Services;

public enum ClipboardCopyStatus { Copied, Busy, Changed, Failed, MissingFile, Canceled }

public static class ClipboardRetryService
{
    public static async Task<ClipboardCopyStatus> CopyAsync(Func<ClipboardCopyStatus> attempt,
        Func<bool> isCurrent, Func<Task>? wait = null)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(isCurrent);
        wait ??= static () => Task.Delay(80);
        for (var i = 0; i < 3; i++)
        {
            if (!isCurrent()) return ClipboardCopyStatus.Canceled;
            try
            {
                var result = attempt();
                if (result != ClipboardCopyStatus.Busy) return result;
            }
            catch (FileNotFoundException) { return ClipboardCopyStatus.MissingFile; }
            catch (Exception) { return ClipboardCopyStatus.Failed; }
            if (i < 2) await wait();
        }
        return ClipboardCopyStatus.Failed;
    }
}
