using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Buffers.Binary;
using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.App;

internal static class SavedFileClipboard
{
    public static void Copy(string path) => Clipboard.SetFileDropList(CreateFileDropList(path));

    // Sequence check and write share the native clipboard lock: no delayed overwrite of newer content.
    internal static ClipboardCopyStatus TryCopy(nint owner, string path, bool pathOnly, uint expectedSequence)
    {
        var bytes = CreatePayload(path, pathOnly);
        var memory = GlobalAlloc(0x0002, (nuint)bytes.Length);
        if (memory == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            var address = GlobalLock(memory);
            if (address == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            try { Marshal.Copy(bytes, 0, address, bytes.Length); }
            finally { GlobalUnlock(memory); }
            return WithClipboard(expectedSequence, () => OpenClipboard(owner), GetSequenceNumber, () =>
            {
                if (!EmptyClipboard() || SetClipboardData(pathOnly ? 13u : 15u, memory) == 0)
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                memory = 0; // Ownership transferred to Windows.
            }, () => CloseClipboard());
        }
        finally { if (memory != 0) GlobalFree(memory); }
    }

    internal static ClipboardCopyStatus WithClipboard(uint expectedSequence, Func<bool> open,
        Func<uint> sequence, Action replace, Action close)
    {
        if (!open()) return ClipboardCopyStatus.Busy;
        try
        {
            if (sequence() != expectedSequence) return ClipboardCopyStatus.Changed;
            replace();
            return ClipboardCopyStatus.Copied;
        }
        finally { close(); }
    }

    internal static byte[] CreatePayload(string path, bool pathOnly)
    {
        var fullPath = CreateFileDropList(path)[0]!;
        if (pathOnly) return Encoding.Unicode.GetBytes(fullPath + '\0');
        // DROPFILES: 20-byte header, wide-character path list terminated by two NULs.
        var names = Encoding.Unicode.GetBytes(fullPath + "\0\0");
        var payload = new byte[20 + names.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(payload, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(16), 1);
        names.CopyTo(payload, 20);
        return payload;
    }

    #pragma warning disable SYSLIB1054
    [DllImport("user32.dll", EntryPoint = "GetClipboardSequenceNumber")]
    internal static extern uint GetSequenceNumber();
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetClipboardData(uint format, nint memory);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalAlloc(uint flags, nuint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalLock(nint memory);
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(nint memory);
    [DllImport("kernel32.dll")]
    private static extern nint GlobalFree(nint memory);
    #pragma warning restore SYSLIB1054

    internal static StringCollection CreateFileDropList(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath)) throw new FileNotFoundException(null, fullPath);
        return new StringCollection { fullPath };
    }
}
