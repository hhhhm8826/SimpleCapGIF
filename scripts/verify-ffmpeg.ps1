[CmdletBinding()]
param([string]$BinRoot, [switch]$Minimal)

$ErrorActionPreference = 'Stop'

function Get-Sha256([string]$Path) {
    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $sha256 = [System.Security.Cryptography.SHA256]::Create()
        try {
            return [System.BitConverter]::ToString($sha256.ComputeHash($stream)).Replace('-', '').ToLowerInvariant()
        }
        finally {
            $sha256.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }
}

if ([string]::IsNullOrWhiteSpace($BinRoot)) {
    $BinRoot = & (Join-Path $PSScriptRoot 'fetch-ffmpeg.ps1') -Minimal:$Minimal
}

$ffmpeg = Join-Path $BinRoot 'ffmpeg.exe'
$ffprobe = Join-Path $BinRoot 'ffprobe.exe'
$expectedFfmpeg = 'e674aa31bc9e6f56f955c7ce87a194a5f949f67545b59f723f155053acb1269d'
$expectedFfprobe = 'ac9bf61f6f6f642e7f655e86ff60c7fe5670eebd16c18de3a9bbf81af03c50db'
if ($Minimal) {
    $manifest = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'dependencies/ffmpeg-minimal.json') -Raw | ConvertFrom-Json
    $expectedFfmpeg = $manifest.outputs.'ffmpeg.exe'.sha256
    $expectedFfprobe = $manifest.outputs.'ffprobe.exe'.sha256
    if ([string]::IsNullOrWhiteSpace($expectedFfmpeg) -or [string]::IsNullOrWhiteSpace($expectedFfprobe)) { throw 'Minimal output hashes are not pinned.' }
}

foreach ($item in @(@($ffmpeg, $expectedFfmpeg), @($ffprobe, $expectedFfprobe))) {
    if (-not (Test-Path -LiteralPath $item[0])) { throw "Missing FFmpeg component: $($item[0])" }
    $hash = Get-Sha256 $item[0]
    if ($hash -ne $item[1]) { throw "Checksum mismatch for $($item[0])" }
}

$version = (& $ffmpeg -hide_banner -version 2>&1 | Out-String)
if ($LASTEXITCODE -ne 0) { throw 'FFmpeg version query failed.' }
if ($Minimal -and ($version -notmatch [regex]::Escape($manifest.ffmpegSourceVersion) -or $version -notmatch '--disable-autodetect')) { throw 'Unexpected minimal FFmpeg version/configuration.' }
if ($version -match '--enable-gpl|--enable-nonfree|--enable-libx264|--enable-libx265') { throw 'Forbidden FFmpeg build flags were found.' }
if ($version -notmatch '--enable-libwebp') { throw 'FFmpeg libwebp support is missing.' }
$encoders = (& $ffmpeg -hide_banner -encoders 2>&1 | Out-String)
if ($LASTEXITCODE -ne 0) { throw 'FFmpeg encoder query failed.' }
$filters = (& $ffmpeg -hide_banner -filters 2>&1 | Out-String)
if ($LASTEXITCODE -ne 0) { throw 'FFmpeg filter query failed.' }
foreach ($required in @('ffv1', 'gif', 'libwebp_anim')) { if ($encoders -notmatch $required) { throw "Missing encoder: $required" } }
foreach ($required in @('split', 'palettegen', 'paletteuse', 'settb', 'setpts', 'format', 'scale')) { if ($filters -notmatch "\b$required\b") { throw "Missing filter: $required" } }
$probeVersion = (& $ffprobe -hide_banner -version 2>&1 | Out-String)
if ($LASTEXITCODE -ne 0) { throw 'FFprobe version query failed.' }
if ($Minimal -and $probeVersion -notmatch [regex]::Escape($manifest.ffmpegSourceVersion)) { throw 'Unexpected minimal ffprobe version.' }

Write-Output "Verified FFmpeg at $BinRoot"
