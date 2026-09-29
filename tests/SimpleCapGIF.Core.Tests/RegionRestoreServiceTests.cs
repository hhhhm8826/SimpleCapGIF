using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;
using Monitor = SimpleCapGIF.Core.Services.RegionRestoreService.Monitor;

namespace SimpleCapGIF.Core.Tests;

public sealed class RegionRestoreServiceTests
{
    private static readonly PixelRect OldBounds = new(-1920, -200, 1920, 1080);
    private static readonly PixelRect OldRegion = new(-1800, -100, 800, 450);
    private static readonly RegionPlacement Placement = RegionRestoreService.Remember("device-interface", OldBounds, OldRegion);
    private static readonly PixelSize LegacySize = new(960, 540);

    [Fact]
    public void LegacySettingsUseSizeAndInvalidPlacementUsesDefaultSize()
    {
        var monitor = new Monitor("cursor", OldBounds);
        Assert.Equal(RegionRestoreService.Center(LegacySize, OldBounds),
            RegionRestoreService.Restore(null, LegacySize, [monitor], monitor).Region);
        Assert.Equal(RegionRestoreService.Center(new PixelSize(800, 450), OldBounds),
            RegionRestoreService.Restore(Placement with { Width = 1 }, LegacySize, [monitor], monitor).Region);
    }

    [Fact]
    public void SameMonitorRestoresExactPhysicalPixelsRegardlessOfDpi()
    {
        var monitor = new Monitor(Placement.MonitorId, OldBounds);
        Assert.Equal(OldRegion, RegionRestoreService.Restore(Placement, LegacySize, [monitor], monitor).Region);
    }

    [Fact]
    public void RepositionedMonitorKeepsRelativePixels()
    {
        var monitor = new Monitor(Placement.MonitorId, new PixelRect(100, 300, 1920, 1080));
        Assert.Equal(new PixelRect(220, 400, 800, 450),
            RegionRestoreService.Restore(Placement, LegacySize, [monitor], monitor).Region);
    }

    [Theory]
    [InlineData(1080, 1920, 0, 353, 800, 450)]
    [InlineData(960, 540, 0, 0, 800, 450)]
    [InlineData(640, 360, 0, 0, 640, 360)]
    public void ResolutionOrRotationMapsCenterAndClamps(int width, int height, int x, int y, int regionWidth, int regionHeight)
    {
        var monitor = new Monitor(Placement.MonitorId, new PixelRect(0, 0, width, height));
        var result = RegionRestoreService.Restore(Placement, LegacySize, [monitor], monitor);
        Assert.Equal(new PixelRect(x, y, regionWidth, regionHeight), result.Region);
        Assert.True(monitor.Bounds.Contains(result.Region));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingOrAmbiguousMonitorCentersSavedSize(bool ambiguous)
    {
        var fallback = new Monitor("cursor", new PixelRect(0, 0, 1920, 1080));
        var old = new Monitor(Placement.MonitorId, OldBounds);
        Monitor[] monitors = ambiguous ? [old, old, fallback] : [fallback];
        var result = RegionRestoreService.Restore(Placement, LegacySize, monitors, fallback);
        Assert.Equal(fallback, result.Monitor);
        Assert.Equal(new PixelRect(560, 315, 800, 450), result.Region);
    }

    [Fact]
    public void MissingIdentityUsesFallback()
    {
        var monitor = new Monitor("", new PixelRect(0, 0, 1920, 1080));
        Assert.Equal(new PixelRect(560, 315, 800, 450),
            RegionRestoreService.Restore(Placement with { MonitorId = "" }, LegacySize, [monitor], monitor).Region);
    }

    [Fact]
    public void InvalidBoundsAndOverflowAreRejected()
    {
        Assert.False(RegionRestoreService.IsValid(Placement with { MonitorX = int.MaxValue }));
        Assert.False(RegionRestoreService.IsValid(Placement with { OffsetX = int.MaxValue }));
        Assert.False(RegionRestoreService.IsValid(Placement with { Width = 159 }));
        Assert.False(RegionRestoreService.IsValid(Placement with { Height = -1 }));
        Assert.False(RegionRestoreService.IsValid(Placement with { MonitorHeight = 0 }));
    }

    [Theory]
    [InlineData("{\"Width\":999999999999999999999}")]
    [InlineData("{\"Width\":\"NaN\"}")]
    [InlineData("{\"Width\":1,\"Height\":1}")]
    public async Task CorruptPlacementPreservesOtherSettings(string placementJson)
    {
        var path = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, $$"""
                {"SaveFolder":"C:\\captures","Recording":{"GlobalHotKey":"Disabled"},"LastCustomRegion":{{placementJson}}}
                """);
            var settings = await new JsonSettingsStore(path).LoadAsync();
            Assert.Equal(@"C:\captures", settings.SaveFolder);
            Assert.Equal(GlobalHotKeyPreset.Disabled, settings.Recording.GlobalHotKey);
            Assert.Null(settings.LastCustomRegion);
            Assert.Equal(new PixelSize(800, 450), settings.LastCustomRegionSize);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task MissingNewGeometryFieldsKeepLegacySize()
    {
        var path = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, """
                {"LastCustomRegion":{"MonitorId":"old-device"},"LastCustomRegionSize":{"Width":960,"Height":540},"SaveFolder":"C:\\captures"}
                """);
            var settings = await new JsonSettingsStore(path).LoadAsync();
            Assert.Null(settings.LastCustomRegion);
            Assert.Equal(new PixelSize(960, 540), settings.LastCustomRegionSize);
            Assert.Equal(@"C:\captures", settings.SaveFolder);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("999999999999999999999999")]
    [InlineData("\"invalid\"")]
    [InlineData("2")]
    public async Task UnknownOrDamagedSchemaPreservesUnrelatedLegacySettings(string schema)
    {
        var path = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, $$$"""
                {"SchemaVersion":{{{schema}}},"SaveFolder":"C:\\captures","LastCustomRegionSize":{"Width":960,"Height":540}}
                """);
            var settings = await new JsonSettingsStore(path).LoadAsync();
            Assert.Equal(@"C:\captures", settings.SaveFolder);
            Assert.Equal(new PixelSize(960, 540), settings.LastCustomRegionSize);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"Width\":-1,\"Height\":450}")]
    [InlineData("{\"Width\":999999999999999999999,\"Height\":450}")]
    public async Task InvalidLegacySizeDoesNotResetSaveFolder(string sizeJson)
    {
        var path = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, $$"""
                {"LastCustomRegionSize":{{sizeJson}},"SaveFolder":"C:\\captures"}
                """);
            var settings = await new JsonSettingsStore(path).LoadAsync();
            Assert.Equal(@"C:\captures", settings.SaveFolder);
            Assert.Equal(new PixelSize(800, 450), settings.LastCustomRegionSize);
        }
        finally { File.Delete(path); }
    }
}
