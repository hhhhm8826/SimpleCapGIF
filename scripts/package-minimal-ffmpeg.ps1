[CmdletBinding()]
param(
    [string]$BuildRoot,
    [Parameter(Mandatory)][string]$QualificationRoot,
    [Parameter(Mandatory)][string]$OutputArchive
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($BuildRoot)) { $BuildRoot = Join-Path $repoRoot 'artifacts/minimal-ffmpeg' }
$manifestPath = Join-Path $repoRoot 'dependencies/ffmpeg-minimal.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($null -eq $manifest.outputs) { throw 'Qualification and reviewed binary hashes must be pinned before packaging.' }
$qualification = Get-Content -LiteralPath (Join-Path $QualificationRoot 'production-verification.json') -Raw | ConvertFrom-Json
$smoke = Get-Content -LiteralPath (Join-Path $QualificationRoot 'smoke-results.json') -Raw | ConvertFrom-Json
if (-not $smoke.ffv1PixelEquality -or -not $qualification.gifVerified -or -not $qualification.animatedWebPVerified -or -not $qualification.stillWebPNormalizedAndVerified) { throw 'Candidate functional qualification is incomplete.' }
if ($qualification.ffmpegSha256.ToLowerInvariant() -ne $manifest.outputs.'ffmpeg.exe'.sha256 -or $qualification.ffprobeSha256.ToLowerInvariant() -ne $manifest.outputs.'ffprobe.exe'.sha256) { throw 'Qualification does not describe the pinned candidate.' }
if (Test-Path -LiteralPath $OutputArchive) { throw 'Refusing to overwrite an existing dependency archive.' }
$stage = Join-Path $BuildRoot ('package-' + [Guid]::NewGuid().ToString('N'))
foreach ($name in @('bin','licenses','sources','rebuild/scripts','rebuild/dependencies')) {
    New-Item -ItemType Directory -Force -Path (Join-Path $stage $name) | Out-Null
}
foreach ($name in @('ffmpeg.exe','ffprobe.exe')) {
    $source = Join-Path $BuildRoot ('output/' + $name)
    $expected = $manifest.outputs.$name
    if ((Get-FileHash -LiteralPath $source).Hash.ToLowerInvariant() -ne $expected.sha256 -or (Get-Item -LiteralPath $source).Length -ne $expected.bytes) {
        throw "Qualified binary mismatch: $name"
    }
    Copy-Item -LiteralPath $source -Destination (Join-Path $stage ('bin/' + $name))
}
foreach ($source in $manifest.sources) {
    $archive = Join-Path $BuildRoot ('downloads/' + $source.archive)
    if ((Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant() -ne $source.sha256) { throw 'Corresponding source hash mismatch.' }
    Copy-Item -LiteralPath $archive -Destination (Join-Path $stage 'sources')
}
$notices = @{
    'sources/ffmpeg/COPYING.LGPLv3' = 'LICENSE.txt'
    'sources/ffmpeg/COPYING.GPLv3' = 'licenses/FFmpeg-GPLv3-terms.txt'
    'sources/libwebp/COPYING' = 'licenses/libwebp-COPYING.txt'
    'sources/libwebp/PATENTS' = 'licenses/libwebp-PATENTS.txt'
    'sources/libwebp/AUTHORS' = 'licenses/libwebp-AUTHORS.txt'
    'tools/usr/share/doc/mingw-w64-common/copyright' = 'licenses/MinGW-runtime-copyright.txt'
    'tools/usr/share/doc/gcc-mingw-w64-base/copyright' = 'licenses/GCC-runtime-exception-and-copyright.txt'
}
foreach ($entry in $notices.GetEnumerator()) {
    Copy-Item -LiteralPath (Join-Path $BuildRoot $entry.Key) -Destination (Join-Path $stage $entry.Value)
}
Copy-Item -LiteralPath (Join-Path $BuildRoot 'output/build-inputs.json') -Destination (Join-Path $stage 'rebuild/dependencies/ffmpeg-minimal.json')
Copy-Item -LiteralPath (Join-Path $BuildRoot 'output/build-report.json') -Destination $stage
Copy-Item -LiteralPath (Join-Path $QualificationRoot 'production-verification.json'), (Join-Path $QualificationRoot 'smoke-results.json') -Destination $stage
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'build-minimal-ffmpeg.py') -Destination (Join-Path $stage 'rebuild/scripts')
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs/ffmpeg-minimal-build.md') -Destination (Join-Path $stage 'rebuild/README.md')
$destination = [IO.Path]::GetFullPath($OutputArchive)
New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($destination)) | Out-Null
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $destination -CompressionLevel Optimal
[ordered]@{ path=$destination;bytes=(Get-Item $destination).Length;sha256=(Get-FileHash $destination).Hash.ToLowerInvariant() } | ConvertTo-Json
