using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SimpleCapGIF.Windows.Display;

internal static partial class SdrWhiteLevel
{
    // CCD structures use 4-byte LUID alignment, including on x64.
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    internal struct DisplayPath
    {
        [FieldOffset(0)] internal ulong SourceAdapter;
        [FieldOffset(8)] internal uint SourceId;
        [FieldOffset(20)] internal ulong TargetAdapter;
        [FieldOffset(28)] internal uint TargetId;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct Header
    {
        internal uint Type;
        internal uint Size;
        internal ulong Adapter;
        internal uint Id;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private unsafe struct SourceName
    {
        internal Header Header;
        internal fixed char Name[32];
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct WhiteLevel
    {
        internal Header Header;
        internal uint Value;
    }

    [LibraryImport("user32.dll")]
    private static partial int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

    [LibraryImport("user32.dll")]
    private static unsafe partial int QueryDisplayConfig(uint flags, ref uint paths, DisplayPath* pathArray,
        ref uint modes, byte* modeArray, nint topology);

    [LibraryImport("user32.dll")]
    private static unsafe partial int DisplayConfigGetDeviceInfo(void* request);

    internal static float ToScale(uint whiteLevel) => whiteLevel == 0 ? 1f : 1000f / whiteLevel;

    internal static unsafe float GetScale(string deviceName)
    {
        const uint activePaths = 2;
        // A display change between the two calls can resize the buffers.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (GetDisplayConfigBufferSizes(activePaths, out var paths, out var modes) != 0) break;
            var pathBuffer = new DisplayPath[paths];
            var modeBuffer = new byte[checked((int)modes * 64)];
            fixed (DisplayPath* pathPointer = pathBuffer)
            fixed (byte* modePointer = modeBuffer)
            {
                var result = QueryDisplayConfig(activePaths, ref paths, pathPointer, ref modes, modePointer, 0);
                if (result == 122) continue; // ERROR_INSUFFICIENT_BUFFER
                if (result != 0) break;
            }

            float? scale = null;
            for (var index = 0; index < paths; index++)
            {
                var path = pathBuffer[index];
                var name = new SourceName
                {
                    Header = new Header { Type = 1, Size = (uint)sizeof(SourceName), Adapter = path.SourceAdapter, Id = path.SourceId },
                };
                if (DisplayConfigGetDeviceInfo(&name) != 0 ||
                    !string.Equals(new string(name.Name), deviceName, StringComparison.OrdinalIgnoreCase)) continue;
                var level = new WhiteLevel
                {
                    Header = new Header { Type = 11, Size = (uint)sizeof(WhiteLevel), Adapter = path.TargetAdapter, Id = path.TargetId },
                };
                if (DisplayConfigGetDeviceInfo(&level) != 0 || level.Value == 0) continue;
                var candidate = ToScale(level.Value);
                // Mirrored targets with different white levels are ambiguous.
                if (scale.HasValue && scale.Value != candidate)
                {
                    Trace.WriteLine($"Ambiguous SDR white level for {deviceName}; using the 80-nit reference.");
                    return 1f;
                }
                scale = candidate;
            }
            if (scale.HasValue) return scale.Value;
            break;
        }
        Trace.WriteLine($"SDR white level unavailable for {deviceName}; using the 80-nit reference.");
        return 1f;
    }
}
