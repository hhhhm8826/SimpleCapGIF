[CmdletBinding()]
param([switch]$Force, [switch]$Minimal)

$ErrorActionPreference = 'Stop'

if ($Minimal) {
    if ($Force) { throw 'Minimal artifacts are immutable; use a fresh restore destination instead of Force.' }
    & (Join-Path $PSScriptRoot 'restore-minimal-ffmpeg.ps1')
    return
}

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

$version = '8.1.2-31-g8c9502e9b0'
$archiveName = 'ffmpeg-n8.1.2-31-g8c9502e9b0-win64-lgpl-8.1.zip'
$url = 'https://github.com/hhhhm8826/SimpleCapGIF/releases/download/ffmpeg-n8.1.2-31-g8c9502e9b0-20260726/' + $archiveName
$expectedHash = '923522df4e21c84cf6bd533ad690ea9b134087b38a95535a35abd786c25445c9'
$repoRoot = Split-Path -Parent $PSScriptRoot
$cacheRoot = Join-Path $repoRoot 'artifacts\dependencies\ffmpeg'
$archivePath = Join-Path $cacheRoot $archiveName
$extractRoot = Join-Path $cacheRoot $version
$binRoot = Join-Path $extractRoot 'ffmpeg-n8.1.2-31-g8c9502e9b0-win64-lgpl-8.1\bin'

New-Item -ItemType Directory -Force -Path $cacheRoot | Out-Null
if ($Force -or -not (Test-Path -LiteralPath $archivePath)) {
    Invoke-WebRequest -Uri $url -OutFile $archivePath -UseBasicParsing
}

$actualHash = Get-Sha256 $archivePath
if ($actualHash -ne $expectedHash) {
    throw "FFmpeg archive SHA-256 mismatch. Expected $expectedHash, got $actualHash."
}

if ($Force -and (Test-Path -LiteralPath $extractRoot)) {
    Remove-Item -LiteralPath $extractRoot -Recurse -Force
}
if (-not (Test-Path -LiteralPath $binRoot)) {
    Expand-Archive -LiteralPath $archivePath -DestinationPath $extractRoot
}

Write-Output $binRoot
