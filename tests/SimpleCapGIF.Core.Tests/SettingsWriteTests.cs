using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Core.Services;

namespace SimpleCapGIF.Core.Tests;

public sealed class SettingsWriteTests
{
    [Fact]
    public async Task ConcurrentInstancesWriteInRequestOrderAndFreezeSnapshots()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var saves = new List<Task>();
            for (var i = 0; i < 100; i++)
            {
                var ratios = new Dictionary<string, double> { ["value"] = i };
                saves.Add(new JsonSettingsStore(path).SaveAsync(new AppSettings { SaveFolder = i.ToString(System.Globalization.CultureInfo.InvariantCulture), CalibrationRatios = ratios }));
                ratios["value"] = -1;
            }
            // Shutdown awaits the final snapshot, which must also flush all earlier requests.
            await saves[^1];
            Assert.All(saves, task => Assert.True(task.IsCompletedSuccessfully));
            var actual = await new JsonSettingsStore(path).LoadAsync();
            Assert.Equal("99", actual.SaveFolder);
            Assert.Equal(99, actual.CalibrationRatios["value"]);
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task FailedReplacementPreservesOldFileAndForeignTemporaryFileThenRecovers()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new JsonSettingsStore(path);
            await store.SaveAsync(new AppSettings { SaveFolder = "old" });
            var original = await File.ReadAllBytesAsync(path);
            var foreign = path + ".other-process.tmp";
            await File.WriteAllTextAsync(foreign, "unrelated");
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var error = await Record.ExceptionAsync(() => store.SaveAsync(new AppSettings { SaveFolder = "failed" }));
                Assert.True(error is IOException or UnauthorizedAccessException);
            }
            Assert.Equal(original, await File.ReadAllBytesAsync(path));
            Assert.Equal("unrelated", await File.ReadAllTextAsync(foreign));
            Assert.Single(Directory.GetFiles(directory, "*.tmp"));
            await store.SaveAsync(new AppSettings { SaveFolder = "latest" });
            Assert.Equal("latest", (await store.LoadAsync()).SaveFolder);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
