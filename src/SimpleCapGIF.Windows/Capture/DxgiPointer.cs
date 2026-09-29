using SimpleCapGIF.Core.Geometry;
using Vortice.DXGI;

namespace SimpleCapGIF.Windows.Capture;

// One shape per duplication session, refreshed by DXGI shape notifications (including animation).
internal sealed class DxgiPointer
{
    internal const int MaximumShapeBytes = 1024 * 1024;
    private byte[] _shape = [];
    private OutduplPointerShapeInfo _info;
    private int _length;
    private int _x;
    private int _y;
    private bool _visible;

    internal unsafe void Update(IDXGIOutputDuplication duplication, OutduplFrameInfo frame)
    {
        if (frame.LastMouseUpdateTime != 0)
        {
            _visible = frame.PointerPosition.Visible;
            _x = frame.PointerPosition.Position.X;
            _y = frame.PointerPosition.Position.Y;
        }
        if (frame.PointerShapeBufferSize == 0) return;
        if (frame.PointerShapeBufferSize > MaximumShapeBytes) { _length = 0; return; }
        if (_shape.Length < frame.PointerShapeBufferSize) _shape = new byte[frame.PointerShapeBufferSize];
        fixed (byte* buffer = _shape)
        {
            duplication.GetFramePointerShape((uint)_shape.Length, (nint)buffer, out var required, out _info).CheckError();
            _length = checked((int)required);
        }
    }

    internal void Composite(byte[] target, PixelSize output, PixelRect localRegion)
    {
        if (!_visible || _length == 0) return; // Hidden or already embedded in the desktop texture.
        Blend(target, output, _shape.AsSpan(0, _length), _info, _x, _y, localRegion);
    }

    internal static void Blend(Span<byte> target, PixelSize output, ReadOnlySpan<byte> shape, OutduplPointerShapeInfo info,
        int pointerX, int pointerY, PixelRect region)
    {
        var type = (int)info.Type;
        if (type is not (1 or 2 or 4) || info.Width == 0 || info.Height == 0 || info.Pitch == 0) return;
        if (type == 1 && (info.Height < 2 || (info.Height & 1) != 0)) return;
        if ((long)info.Pitch * info.Height > shape.Length || (long)output.Area * 4 > target.Length) return;
        var height = type == 1 ? info.Height / 2 : info.Height;
        if (type == 1 ? info.Pitch < (info.Width + 7L) / 8 : info.Pitch < info.Width * 4L) return;
        var scaleX = output.Width / (double)region.Width;
        var scaleY = output.Height / (double)region.Height;
        // DXGI position already names the shape's top-left; do not subtract HotSpot again.
        var left = (pointerX - region.X) * scaleX;
        var top = (pointerY - region.Y) * scaleY;
        var firstX = Math.Max(0, (int)Math.Floor(left));
        var firstY = Math.Max(0, (int)Math.Floor(top));
        var lastX = Math.Min(output.Width, (int)Math.Ceiling(left + info.Width * scaleX));
        var lastY = Math.Min(output.Height, (int)Math.Ceiling(top + height * scaleY));
        for (var y = firstY; y < lastY; y++)
        for (var x = firstX; x < lastX; x++)
        {
            var sourceX = Math.Clamp((int)((x - left) / scaleX), 0, (int)info.Width - 1);
            var sourceY = Math.Clamp((int)((y - top) / scaleY), 0, (int)height - 1);
            var pixel = (y * output.Width + x) * 4;
            if (type == 1)
            {
                var mask = 0x80 >> (sourceX % 8);
                var offset = checked(sourceY * (int)info.Pitch + sourceX / 8);
                var and = (shape[offset] & mask) == 0 ? 0 : 255;
                var xor = (shape[offset + checked((int)(height * info.Pitch))] & mask) == 0 ? 0 : 255;
                for (var channel = 0; channel < 3; channel++) target[pixel + channel] = (byte)((target[pixel + channel] & and) ^ xor);
            }
            else
            {
                var offset = checked(sourceY * (int)info.Pitch + sourceX * 4);
                var alpha = shape[offset + 3];
                for (var channel = 0; channel < 3; channel++)
                    target[pixel + channel] = type == 4
                        ? alpha == 255 ? (byte)(target[pixel + channel] ^ shape[offset + channel]) : shape[offset + channel]
                        : (byte)((shape[offset + channel] * alpha + target[pixel + channel] * (255 - alpha)) / 255);
            }
            target[pixel + 3] = 255;
        }
    }
}
