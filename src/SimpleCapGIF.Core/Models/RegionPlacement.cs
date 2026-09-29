namespace SimpleCapGIF.Core.Models;

// Persist raw integers so malformed geometry can be rejected independently of other settings.
public sealed record RegionPlacement
{
    public string MonitorId { get; init; } = string.Empty;
    public int MonitorX { get; init; }
    public int MonitorY { get; init; }
    public int MonitorWidth { get; init; }
    public int MonitorHeight { get; init; }
    public int OffsetX { get; init; }
    public int OffsetY { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
}
