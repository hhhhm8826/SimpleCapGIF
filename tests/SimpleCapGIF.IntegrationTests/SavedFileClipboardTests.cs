using System.IO;
using SimpleCapGIF.App;
using System.Buffers.Binary;
using System.Text;
using System.Windows.Input;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.IntegrationTests;

public sealed class SavedFileClipboardTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClipboardSequenceIsCheckedUnderLockBeforeAnyReplacement(bool changed)
    {
        var locked = false;
        var replacements = 0;
        var result = SavedFileClipboard.WithClipboard(10,
            () => { locked = true; return true; },
            () => { Assert.True(locked); return changed ? 11u : 10u; },
            () => { Assert.True(locked); replacements++; }, () => locked = false);
        Assert.False(locked);
        Assert.Equal(changed ? 0 : 1, replacements);
        Assert.Equal(changed ? ClipboardCopyStatus.Changed : ClipboardCopyStatus.Copied, result);
    }

    [Fact]
    public void FailedReplacementStillClosesClipboard()
    {
        var closed = false;
        Assert.Throws<IOException>(() => SavedFileClipboard.WithClipboard(1, () => true, () => 1,
            () => throw new IOException(), () => closed = true));
        Assert.True(closed);
    }

    [Theory]
    [InlineData("gif")]
    [InlineData("webp")]
    public void FileDropListContainsOnlyTheAbsoluteSavedFilePath(string extension)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"SimpleCapGIF-clipboard-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, $"recording with spaces.{extension}");
            File.WriteAllBytes(path, [1]);

            var files = SavedFileClipboard.CreateFileDropList(path);

            var copiedPath = Assert.Single(files.Cast<string>());
            Assert.Equal(Path.GetFullPath(path), copiedPath);
            var payload = SavedFileClipboard.CreatePayload(path, pathOnly: false);
            Assert.Equal(20u, BinaryPrimitives.ReadUInt32LittleEndian(payload));
            Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(16)));
            Assert.Equal(Path.GetFullPath(path) + "\0\0", Encoding.Unicode.GetString(payload, 20, payload.Length - 20));
            Assert.Equal(Path.GetFullPath(path) + "\0", Encoding.Unicode.GetString(SavedFileClipboard.CreatePayload(path, pathOnly: true)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(CaptureUiState.Selecting, true, false, ModifierKeys.Control, true)]
    [InlineData(CaptureUiState.Completed, true, false, ModifierKeys.Control | ModifierKeys.Shift, true)]
    [InlineData(CaptureUiState.Completed, false, false, ModifierKeys.Control, false)]
    [InlineData(CaptureUiState.Selecting, true, true, ModifierKeys.Control, false)]
    [InlineData(CaptureUiState.Recording, true, false, ModifierKeys.Control, false)]
    [InlineData(CaptureUiState.Countdown, true, false, ModifierKeys.Control, false)]
    [InlineData(CaptureUiState.Encoding, true, false, ModifierKeys.Control, false)]
    [InlineData(CaptureUiState.Selecting, true, false, ModifierKeys.Control | ModifierKeys.Alt, false)]
    public void CopyShortcutsRequireLocalNonEditingFocus(CaptureUiState state, bool focused, bool editing, ModifierKeys modifiers, bool expected) =>
        Assert.Equal(expected, MainWindow.ShouldCopyRecentResult(state, focused, editing, Key.C, modifiers));

    [Fact]
    public void MissingSavedFileCannotBeCopied()
    {
        var path = Path.Combine(Path.GetTempPath(), $"SimpleCapGIF-missing-{Guid.NewGuid():N}.gif");

        var exception = Assert.Throws<FileNotFoundException>(() => SavedFileClipboard.CreateFileDropList(path));

        Assert.Equal(Path.GetFullPath(path), exception.FileName);
    }
}
