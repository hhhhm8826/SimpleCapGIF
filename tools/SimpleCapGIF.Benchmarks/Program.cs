using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SimpleCapGIF.Core.Geometry;
using SimpleCapGIF.Core.Models;
using SimpleCapGIF.Windows.Encoding;

if (args.Length > 0 && args[0] == "--compare")
{
    if (args.Length != 5) throw new ArgumentException("--compare <reference-root> <minimal-root> <fixed-fixtures> <fresh-output-directory>");
    await ToolComparison.RunAsync(args[1..]);
    return;
}

if (args.Length > 0 && args[0] is "--stress" or "--stress-high")
{
    if (args.Length != 2) throw new ArgumentException("Usage: --stress <fresh-output-directory>");
    try { await StressBenchmark.RunAsync(Path.GetFullPath(args[1]), highOnly: args[0] == "--stress-high"); }
    catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
    return;
}

if (args.Length > 0 && args[0] == "--verify-smoke")
{
    if (args.Length != 3) throw new ArgumentException("Usage: --verify-smoke <smoke-output-directory> <reference-tool-root>");
    var tools = FfmpegToolchain.ResolveReferenceForComparison(Path.GetFullPath(args[2]));
    await tools.VerifyAsync();
    var output = Path.GetFullPath(args[1]);
    var expected = new RecordedSession(Path.Combine(output, "capture.mkv"), new PixelSize(64, 32), 10, TimeSpan.FromSeconds(1), 10) { UsesTimeGrid = true };
    foreach (var name in new[] { "candidate", "reference" })
    {
        await AnimationFileVerifier.VerifyAsync(tools, AnimationFormat.Gif, Path.Combine(output, name + ".gif"), expected, CancellationToken.None);
        await AnimationFileVerifier.VerifyAsync(tools, AnimationFormat.WebP, Path.Combine(output, name + ".webp"), expected, CancellationToken.None);
    }
    var normalized = Path.Combine(output, "candidate-static-normalized.webp");
    File.Copy(Path.Combine(output, "candidate-static.webp"), normalized);
    await AnimatedWebPNormalizer.EnsureAnimatedAsync(normalized, expected, CancellationToken.None);
    await AnimationFileVerifier.VerifyAsync(tools, AnimationFormat.WebP, normalized, expected, CancellationToken.None);
    using var smoke = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "smoke-results.json")));
    foreach (var item in smoke.RootElement.GetProperty("outputs").EnumerateArray())
    {
        var name = item.GetProperty("tool").GetString() + "." + item.GetProperty("format").GetString();
        var actual = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(output, name))));
        if (actual != item.GetProperty("sha256").GetString()) throw new InvalidDataException("Smoke output changed before production verification: " + name);
    }
    await File.WriteAllTextAsync(Path.Combine(output, "production-verification.json"), JsonSerializer.Serialize(new
    {
        scope = "Production file verification only, not a packaged-runtime test",
        ffmpegSha256 = smoke.RootElement.GetProperty("ffmpegSha256").GetString(),
        ffprobeSha256 = smoke.RootElement.GetProperty("ffprobeSha256").GetString(),
        gifVerified = true, animatedWebPVerified = true, stillWebPNormalizedAndVerified = true,
        normalizedSha256 = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(normalized))),
    }));
    Console.WriteLine("Production GIF/WebP verification and still-WebP normalization passed. Reference ffprobe used for independent GIF verification; this is not a packaged-runtime test.");
    return;
}

if (args.Length > 0 && args[0] is "--desktop" or "--desktop-reference")
{
    try { await DesktopBenchmark.RunAsync(args[1..], reference: args[0] == "--desktop-reference"); }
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
