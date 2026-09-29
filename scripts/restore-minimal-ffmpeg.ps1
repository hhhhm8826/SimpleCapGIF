[CmdletBinding()]
param([string]$DestinationRoot)

$ErrorActionPreference = 'Stop'
function Get-Sha256([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose(); $stream.Dispose() }
}
$repoRoot = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $repoRoot 'dependencies/ffmpeg-minimal.json') -Raw | ConvertFrom-Json
if ($null -eq $manifest.artifact -or $null -eq $manifest.outputs) { throw 'Qualified FFmpeg artifact is not pinned.' }
$archive = Join-Path $repoRoot $manifest.artifact.path
if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw "Missing pinned FFmpeg archive: $archive" }
if ((Get-Item -LiteralPath $archive).Length -ne $manifest.artifact.bytes -or
    (Get-Sha256 $archive) -ne $manifest.artifact.sha256) {
    throw 'Pinned FFmpeg archive checksum mismatch.'
}
if ([string]::IsNullOrWhiteSpace($DestinationRoot)) {
    $DestinationRoot = Join-Path $repoRoot ('artifacts/dependencies/ffmpeg-minimal/' + $manifest.artifact.sha256)
}
$destination = [IO.Path]::GetFullPath($DestinationRoot)

function Assert-Payload([string]$Root) {
    foreach ($property in $manifest.artifact.files.PSObject.Properties) {
        $path = Join-Path $Root $property.Name
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing pinned FFmpeg payload: $($property.Name)" }
        if ((Get-Item -LiteralPath $path).Length -ne $property.Value.bytes -or
            (Get-Sha256 $path) -ne $property.Value.sha256) {
            throw "Pinned FFmpeg payload checksum mismatch: $($property.Name)"
        }
    }
    foreach ($name in @('ffmpeg.exe', 'ffprobe.exe')) {
        $entry = $manifest.artifact.files.PSObject.Properties['bin/' + $name].Value
        if ($entry.sha256 -ne $manifest.outputs.$name.sha256 -or $entry.bytes -ne $manifest.outputs.$name.bytes) {
            throw "FFmpeg artifact and output manifest disagree: $name"
        }
    }
    $all = @(Get-ChildItem -LiteralPath $Root -Recurse -Force)
    if (@($all | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'FFmpeg payload contains a reparse point.' }
    if (@($all | Where-Object { -not $_.PSIsContainer }).Count -ne @($manifest.artifact.files.PSObject.Properties).Count) {
        throw 'FFmpeg payload contains unexpected files.'
    }
}

if (Test-Path -LiteralPath $destination) {
    # Fail closed on changed/missing cached files; do not hide corruption by falling back.
    Assert-Payload $destination
} else {
    $parent = Split-Path -Parent $destination
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    $staging = Join-Path $parent ('.ffmpeg-extract-' + [Guid]::NewGuid().ToString('N'))
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($archive, $staging)
    Assert-Payload $staging
    # A failed extraction is retained for diagnosis. Never recursively erase user data.
    Move-Item -LiteralPath $staging -Destination $destination
}
Write-Output (Join-Path $destination 'bin')
