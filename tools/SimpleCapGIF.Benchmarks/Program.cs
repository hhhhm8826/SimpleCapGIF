using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Encoding;

if (args.Length > 0 && args[0] == "--desktop")
{
    try { await DesktopBenchmark.RunAsync(args[1..]); }
    catch (Exception exception)
    {
        Console.Error.WriteLine(exception);
        Environment.ExitCode = 1;
    }
    return;
}

// Measures encoding/verification only. It does not claim to measure DXGI or game performance.
if (args.Length != 3) throw new ArgumentException("Usage: <runtime-root> <fixture-tool-root> <new-output-directory>");
var runtime = FfmpegToolchain.Resolve(Path.GetFullPath(args[0]));
await runtime.VerifyAsync();
var fixtureTool = Path.Combine(Path.GetFullPath(args[1]), "ffmpeg.exe");
var directory = Path.GetFullPath(args[2]);
if (Directory.Exists(directory)) throw new IOException("Use a new output directory to preserve previous measurements.");
Directory.CreateDirectory(directory);
var results = new List<object>();
foreach (var scenario in new[] { "static", "scroll", "transitions" })
foreach (var format in new[] { AnimationFormat.Gif, AnimationFormat.WebP })
{
    var fps = format == AnimationFormat.Gif ? 10 : 15;
    var name = $"{scenario}-{format}";
    var source = Path.Combine(directory, name + ".mkv");
    var filter = scenario switch
    {
        "static" => $"color=c=#f3f4f6:s=800x450:r={fps}",
        "scroll" => $"testsrc2=s=800x450:r={fps}",
        _ => $"nullsrc=s=800x450:r={fps},geq=lum='mod(floor(N/3)*83+X+Y,256)':cb=128:cr=128",
    };
    var start = new ProcessStartInfo(fixtureTool) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
    foreach (var argument in new[] { "-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", filter, "-t", "8", "-an", "-pix_fmt", "bgra", "-c:v", "ffv1", "-level", "3", source }) start.ArgumentList.Add(argument);
    using (var process = Process.Start(start) ?? throw new IOException("Fixture process failed to start."))
    {
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        await output;
        if (process.ExitCode != 0) throw new IOException(await error);
    }
    var sourceHash = await HashAsync(source);
    var session = new RecordedSession(source, new PixelSize(800, 450), fps, TimeSpan.FromSeconds(8), fps * 8);
    for (var iteration = 0; iteration < 4; iteration++)
    {
        var path = Path.Combine(directory, $"{name}-{iteration}.{(format == AnimationFormat.Gif ? "gif" : "webp")}");
        var clock = Stopwatch.StartNew();
        var result = await new FfmpegAnimationEncoder(runtime, format).EncodeAsync(session, path, null, CancellationToken.None);
        clock.Stop();
        results.Add(new { scenario, format = format.ToString(), fps, iteration, warmup = iteration == 0, elapsedMs = clock.Elapsed.TotalMilliseconds, result.Bytes, sourceHash, outputHash = await HashAsync(path) });
        Console.WriteLine($"{name} run {iteration}: {clock.Elapsed.TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture)} ms, {result.Bytes} bytes");
        await File.WriteAllTextAsync(Path.Combine(directory, "results.json"), JsonSerializer.Serialize(new
        {
            scope = "Synthetic end-to-end encode + verification + rename; excludes capture and game performance",
            runtime = runtime.Root,
            ffmpegHash = await HashAsync(runtime.FfmpegPath),
            ffprobeHash = await HashAsync(runtime.FfprobePath),
            fixtureToolHash = await HashAsync(fixtureTool),
            results,
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}

static async Task<string> HashAsync(string path)
{
    await using var stream = File.OpenRead(path);
    return Convert.ToHexString(await SHA256.HashDataAsync(stream));
}
