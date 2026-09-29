using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Encoding;

internal static class ToolComparison
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    internal static async Task RunAsync(string[] args)
    {
        var reference = FfmpegToolchain.ResolveReferenceForComparison(Path.GetFullPath(args[0]));
        var minimal = FfmpegToolchain.Resolve(Path.GetFullPath(args[1]));
        await reference.VerifyAsync();
        await minimal.VerifyAsync();
        var fixtures = Path.GetFullPath(args[2]);
        var output = Path.GetFullPath(args[3]);
        if (Directory.Exists(output)) throw new IOException("Use a fresh evidence directory.");
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SIMPLECAPGIF_DIAGNOSTICS_ROOT")))
            throw new InvalidOperationException("Run this comparison with diagnostics disabled for both tools.");
        Directory.CreateDirectory(output);
        var rows = new List<object>();
        foreach (var scenario in new[] { "static", "scroll", "transitions" })
        foreach (var format in new[] { AnimationFormat.Gif, AnimationFormat.WebP })
        {
            var source = Path.Combine(fixtures, $"{scenario}-{format}.mkv");
            var sourceHash = await HashAsync(source);
            var fps = format == AnimationFormat.Gif ? 10 : 15;
            var session = new RecordedSession(source, new PixelSize(800, 450), fps, TimeSpan.FromSeconds(8), fps * 8) { UsesTimeGrid = true };
            for (var iteration = 0; iteration < 4; iteration++)
            foreach (var name in iteration % 2 == 0 ? new[] { "B", "C" } : new[] { "C", "B" })
            {
                var tools = name == "B" ? reference : minimal;
                var file = Path.Combine(output, $"{scenario}-{format}-{iteration}-{name}.{(format == AnimationFormat.Gif ? "gif" : "webp")}");
                var clock = Stopwatch.StartNew();
                var result = await new FfmpegAnimationEncoder(tools, format).EncodeAsync(session, file, null, CancellationToken.None);
                var milliseconds = clock.Elapsed.TotalMilliseconds;
                rows.Add(new { scenario, format = format.ToString(), name, iteration, warmup = iteration == 0,
                    milliseconds, result.Bytes, sourceHash, outputHash = await HashAsync(file) });
                await File.WriteAllTextAsync(Path.Combine(output, "results.json"), JsonSerializer.Serialize(new
                {
                    scope = "Same current encoder/timing fix, identical existing fixtures, alternating B/C tools; excludes capture/game",
                    compilerDifference = "Reference GCC 15.2.0; minimal Ubuntu MinGW GCC 13.2.0",
                    referenceRoot = reference.Root, referenceHash = await HashAsync(reference.FfmpegPath),
                    minimalRoot = minimal.Root, minimalHash = await HashAsync(minimal.FfmpegPath),
                    fixtures, rows,
                }, JsonOptions));
                Console.WriteLine($"{scenario}-{format} {iteration} {name}: {milliseconds:F2} ms / {result.Bytes} bytes");
            }
        }
    }
    private static async Task<string> HashAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream));
    }
}
