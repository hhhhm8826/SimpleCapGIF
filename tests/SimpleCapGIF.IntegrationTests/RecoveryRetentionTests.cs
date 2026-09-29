using System.IO;
using System.Text.Json;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Storage;
using SimpleCapGIF.Windows.Encoding;

namespace SimpleCapGIF.IntegrationTests;

public sealed class RecoveryRetentionTests
{
    [Fact]
    public async Task LockedDestinationKeepsPreviousResultAndCanSaveRetainedVideoElsewhere()
    {
        var root = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-retry-" + Guid.NewGuid().ToString("N"));
        var storage = new SessionStorage(root);
        try
        {
            var directory = storage.CreateSessionDirectory();
            using (storage.AcquireSessionLease(directory))
            {
                var tools = FfmpegToolchain.Resolve();
                var raw = Path.Combine(directory, "fixture.bgra");
                await File.WriteAllBytesAsync(raw, Enumerable.Repeat((byte)128, 32 * 32 * 4 * 10).ToArray());
                var video = Path.Combine(directory, "capture.mkv");
                using (var process = FfmpegProcess.Start(tools.FfmpegPath,
                    ["-v", "error", "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", "32x32", "-framerate", "10", "-i", raw, "-c:v", "ffv1", video], false))
                {
                    var error = process.StandardError.ReadToEndAsync();
                    var output = process.StandardOutput.ReadToEndAsync();
                    Assert.Equal(0, await FfmpegProcess.WaitForExitAsync(process, CancellationToken.None));
                    Assert.Equal(string.Empty, await error);
                    _ = await output;
                }
                var session = new RecordedSession(video, new PixelSize(32, 32), 10, TimeSpan.FromSeconds(1), 10) { UsesTimeGrid = true };
                var original = Path.Combine(root, "previous.gif");
                var sentinel = new byte[] { 1, 2, 3, 4 };
                await File.WriteAllBytesAsync(original, sentinel);
                using (var locked = new FileStream(original, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    var encoder = new FfmpegAnimationEncoder(tools, AnimationFormat.Gif);
                    var failure = await Assert.ThrowsAsync<IOException>(() => encoder.EncodeAsync(session, original, null, CancellationToken.None));
                    await CaptureFileVerifier.VerifyAsync(tools, session, CancellationToken.None);
                    storage.PreserveRecovery(session, AnimationFormat.Gif, failure.Message, DateTimeOffset.UtcNow);
                    var result = await encoder.EncodeAsync(session, Path.Combine(root, "other-folder", "retried.gif"), null, CancellationToken.None);
                    Assert.True(result.Bytes > 0);
                    Assert.True(File.Exists(video));
                    Assert.Empty(Directory.EnumerateFiles(root, "*.partial.gif"));
                }
                Assert.Equal(sentinel, await File.ReadAllBytesAsync(original));
            }
            storage.CleanupSession(directory);
            Assert.False(Directory.Exists(directory));
            Assert.True(File.Exists(Path.Combine(root, "other-folder", "retried.gif")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void RetentionExpiresAndCapsInactiveSessionsWhileProtectingActiveOwner()
    {
        var root = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-retention-" + Guid.NewGuid().ToString("N"));
        var storage = new SessionStorage(root);
        var now = DateTimeOffset.UtcNow;
        try
        {
            string Add(int hoursAgo)
            {
                var directory = storage.CreateSessionDirectory();
                var video = Path.Combine(directory, "capture.mkv");
                File.WriteAllBytes(video, new byte[100]);
                storage.PreserveRecovery(new RecordedSession(video, new PixelSize(32, 32), 10, TimeSpan.FromSeconds(1), 10),
                    AnimationFormat.Gif, "Injected destination failure", now.AddHours(-hoursAgo));
                return directory;
            }
            var expired = Add(25);
            var older = Add(3);
            var newer = Add(2);
            var newest = Add(1);
            var active = Add(26);
            using (storage.AcquireSessionLease(active))
            {
                storage.CleanupOrphans(now, 100_000, 2);
                Assert.False(Directory.Exists(expired));
                Assert.False(Directory.Exists(older));
                Assert.True(Directory.Exists(newer));
                Assert.True(Directory.Exists(newest));
                Assert.True(Directory.Exists(active));
                var record = JsonSerializer.Deserialize<SessionStorage.RecoveryRecord>(File.ReadAllText(Path.Combine(newest, "recovery.json")))!;
                Assert.Equal(now.AddHours(23), record.ExpiresAt);
                Assert.Equal("Injected destination failure", record.Failure);
                // A byte cap independent of the count cap also evicts safely.
                storage.CleanupOrphans(now, 1, 3);
                Assert.False(Directory.Exists(newer));
                Assert.False(Directory.Exists(newest));
                Assert.True(Directory.Exists(active));
            }
            storage.CleanupOrphans(now);
            Assert.False(Directory.Exists(active));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void InvalidRecoveryMetadataIsNotKeptForever()
    {
        var root = Path.Combine(Path.GetTempPath(), "SimpleCapGIF-retention-" + Guid.NewGuid().ToString("N"));
        var storage = new SessionStorage(root);
        try
        {
            var directory = storage.CreateSessionDirectory();
            File.WriteAllText(Path.Combine(directory, "recovery.json"), "invalid json");
            Directory.SetLastWriteTimeUtc(directory, DateTime.UtcNow.AddHours(-25));
            storage.CleanupOrphans(DateTimeOffset.UtcNow);
            Assert.False(Directory.Exists(directory));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
