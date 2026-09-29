using System.IO;
using System.Security.Cryptography;

namespace SimpleCapGIF.IntegrationTests;

// Only input generation and independent pixel decoding use the full reference tool.
// Conversion, estimation, capture and production verification use FfmpegToolchain.
internal static class FixtureTools
{
    private static readonly Lazy<string> VerifiedPath = new(FindAndVerify);
    public static string FfmpegPath => VerifiedPath.Value;

    private static string FindAndVerify()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixture-tools", "ffmpeg.exe");
        using var stream = File.OpenRead(path);
        if (Convert.ToHexStringLower(SHA256.HashData(stream)) != "e674aa31bc9e6f56f955c7ce87a194a5f949f67545b59f723f155053acb1269d")
            throw new InvalidDataException("Fixed fixture FFmpeg checksum mismatch.");
        return path;
    }
}
