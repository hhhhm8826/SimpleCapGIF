using SimpleCapGIF.Localization;
using SimpleCapGIF.Core.Models;

namespace SimpleCapGIF.Core.Services;

/// <summary>A fixed output cadence. Missing past slots hold the last recorded image.</summary>
public static class CaptureTimeGrid
{
    public static long CurrentSlot(TimeSpan elapsed, int fps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsed.Ticks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);
        return checked(elapsed.Ticks * fps) / TimeSpan.TicksPerSecond;
    }

    public static long FramesBeforeStop(TimeSpan elapsed, int fps)
    {
        var slot = CurrentSlot(elapsed, fps);
        var remainder = checked(elapsed.Ticks * fps) % TimeSpan.TicksPerSecond;
        return Math.Max(1, slot + (remainder > 0 ? 1 : 0));
    }

    public static int RepeatsBeforeCurrent(TimeSpan elapsed, long written, int fps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(written);
        var missing = Math.Max(0, CurrentSlot(elapsed, fps) - written);
        // Bound catch-up to half a second. Do not hide prolonged stalls with unlimited duplication.
        if (missing > Math.Max(1, fps / 2)) throw new CaptureFailureException(CaptureStopReason.PerformanceLimit, AppStrings.PerformanceTooSlow);
        return checked((int)missing);
    }

    public static TimeSpan FrameTime(long index, int fps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);
        return TimeSpan.FromTicks(checked(index * TimeSpan.TicksPerSecond) / fps);
    }
}
