using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Windows.Capture;
using Vortice.DXGI;

namespace SimpleCapGIF.IntegrationTests;

public sealed class DxgiPointerTests
{
    [Fact]
    public void MonochromeAndXorMasksPreserveInvertBlackAndWhite()
    {
        byte[] target = [64, 64, 64, 255, 64, 64, 64, 255, 64, 64, 64, 255, 64, 64, 64, 255];
        var shape = new OutduplPointerShapeInfo { Type = 1, Width = 4, Height = 2, Pitch = 1 };
        DxgiPointer.Blend(target, new PixelSize(4, 1), [0b11000000, 0b01010000], shape, 0, 0, new PixelRect(0, 0, 4, 1));
        Assert.Equal(new byte[] { 64, 191, 0, 255 }, new[] { target[0], target[4], target[8], target[12] });
    }

    [Fact]
    public void MaskedColorReplacesOrXorsInsteadOfAlphaBlending()
    {
        byte[] target = [64, 64, 64, 255, 64, 64, 64, 255];
        var info = new OutduplPointerShapeInfo { Type = 4, Width = 2, Height = 1, Pitch = 8 };
        DxgiPointer.Blend(target, new PixelSize(2, 1), [12, 24, 36, 0, 255, 255, 255, 255], info, 0, 0, new PixelRect(0, 0, 2, 1));
        Assert.Equal(new byte[] { 12, 24, 36, 255, 191, 191, 191, 255 }, target);
    }

    [Fact]
    public void ColorShapeHonorsPitchCroppingAndOutputScaling()
    {
        byte[] target = new byte[16];
        var info = new OutduplPointerShapeInfo { Type = 2, Width = 1, Height = 1, Pitch = 8 };
        DxgiPointer.Blend(target, new PixelSize(2, 2), [200, 100, 50, 128, 99, 99, 99, 99], info, 10, 20, new PixelRect(10, 20, 1, 1));
        for (var offset = 0; offset < target.Length; offset += 4)
            Assert.Equal(new byte[] { 100, 50, 25, 255 }, target[offset..(offset + 4)]);
        var unchanged = target.ToArray();
        DxgiPointer.Blend(target, new PixelSize(2, 2), [255, 255, 255, 255], info, -20, -20, new PixelRect(10, 20, 1, 1));
        Assert.Equal(unchanged, target);
    }
}
