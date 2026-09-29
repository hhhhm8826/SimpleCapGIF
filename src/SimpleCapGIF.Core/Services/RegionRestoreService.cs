using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;

namespace SimpleCapGIF.Core.Services;

public static class RegionRestoreService
{
    public sealed record Monitor(string Id, PixelRect Bounds);
    public sealed record Result(Monitor Monitor, PixelRect Region);

    public static bool IsValid(RegionPlacement placement) =>
        placement.MonitorWidth >= SelectionRegionService.MinimumWidth &&
        placement.MonitorHeight >= SelectionRegionService.MinimumHeight &&
        (long)placement.MonitorX + placement.MonitorWidth <= int.MaxValue &&
        (long)placement.MonitorY + placement.MonitorHeight <= int.MaxValue &&
        placement.Width >= SelectionRegionService.MinimumWidth &&
        placement.Height >= SelectionRegionService.MinimumHeight &&
        placement.OffsetX >= 0 && placement.OffsetY >= 0 &&
        (long)placement.OffsetX + placement.Width <= placement.MonitorWidth &&
        (long)placement.OffsetY + placement.Height <= placement.MonitorHeight;

    public static RegionPlacement Remember(string monitorId, PixelRect bounds, PixelRect region) => new()
    {
        MonitorId = monitorId,
        MonitorX = bounds.X, MonitorY = bounds.Y,
        MonitorWidth = bounds.Width, MonitorHeight = bounds.Height,
        OffsetX = checked(region.X - bounds.X), OffsetY = checked(region.Y - bounds.Y),
        Width = region.Width, Height = region.Height,
    };

    public static Result Restore(RegionPlacement? placement, PixelSize legacySize,
        IReadOnlyList<Monitor> monitors, Monitor fallback)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        ArgumentNullException.ThrowIfNull(fallback);
        if (placement is null) return new(fallback, Center(legacySize, fallback.Bounds));
        if (!IsValid(placement)) return new(fallback, Center(new PixelSize(800, 450), fallback.Bounds));
        var matches = monitors.Where(m => !string.IsNullOrWhiteSpace(placement.MonitorId) &&
            string.Equals(m.Id, placement.MonitorId, StringComparison.OrdinalIgnoreCase)).ToArray();
        var size = new PixelSize(placement.Width, placement.Height);
        if (matches.Length != 1) return new(fallback, Center(size, fallback.Bounds));
        var monitor = matches[0];
        var bounds = monitor.Bounds;
        var width = Math.Min(size.Width, bounds.Width);
        var height = Math.Min(size.Height, bounds.Height);
        double x = placement.OffsetX, y = placement.OffsetY;
        if (bounds.Width != placement.MonitorWidth || bounds.Height != placement.MonitorHeight)
        {
            x = ((placement.OffsetX + placement.Width / 2d) / placement.MonitorWidth * bounds.Width) - width / 2d;
            y = ((placement.OffsetY + placement.Height / 2d) / placement.MonitorHeight * bounds.Height) - height / 2d;
        }

        var region = new PixelRect(
            checked(bounds.X + (int)Math.Clamp(Math.Round(x), 0, bounds.Width - width)),
            checked(bounds.Y + (int)Math.Clamp(Math.Round(y), 0, bounds.Height - height)), width, height);
        return new(monitor, region);
    }

    public static PixelRect Center(PixelSize size, PixelRect bounds)
    {
        var width = Math.Clamp(size.Width, Math.Min(SelectionRegionService.MinimumWidth, bounds.Width), bounds.Width);
        var height = Math.Clamp(size.Height, Math.Min(SelectionRegionService.MinimumHeight, bounds.Height), bounds.Height);
        return new PixelRect(bounds.X + ((bounds.Width - width) / 2), bounds.Y + ((bounds.Height - height) / 2), width, height);
    }
}
