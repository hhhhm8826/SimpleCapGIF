#requires -Version 7.0
[CmdletBinding()]
param([string]$OutputRoot)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputRoot)) { $OutputRoot = Join-Path $repo 'artifacts/validation' }
$output = [IO.Path]::GetFullPath($OutputRoot)
if (Test-Path -LiteralPath $output) { throw 'Use a fresh validation directory.' }
New-Item -ItemType Directory -Path $output | Out-Null
function Invoke-Dotnet([string]$Log, [string[]]$Arguments) {
    & dotnet @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $output $Log)
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed; see $Log" }
}
Push-Location $repo
try {
    $sourceCommit = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Could not resolve source commit before validation.' }
    $sourceStatus = @(& git status --porcelain)
    if ($LASTEXITCODE -ne 0) { throw 'Could not read source status before validation.' }
    $sourceDirty = $sourceStatus.Count -ne 0
    & (Join-Path $PSScriptRoot 'verify-text-format.ps1')
    Invoke-Dotnet 'restore.log' @('restore', 'SimpleCapGIF.sln')
    Invoke-Dotnet 'build.log' @('build', 'SimpleCapGIF.sln', '-c', 'Release', '--no-restore')
    Invoke-Dotnet 'tests.log' @('test', 'SimpleCapGIF.sln', '-c', 'Release', '--no-build', '--filter', 'Category!=Soak')
    Invoke-Dotnet 'soak.log' @('test', 'tests/SimpleCapGIF.IntegrationTests/SimpleCapGIF.IntegrationTests.csproj', '-c', 'Release', '--no-build', '--filter', 'Category=Soak')
    $packageOutput = @(& (Join-Path $PSScriptRoot 'package.ps1') -OutputRoot (Join-Path $output 'package'))
    $zip = [string]$packageOutput[-1]
    if (-not (Test-Path -LiteralPath $zip -PathType Leaf) -or [IO.Path]::GetExtension($zip) -ne '.zip') { throw 'Missing package ZIP.' }
    $smokeRoot = Join-Path ([IO.Path]::GetTempPath()) ('SimpleCapGIF-validation-' + [Guid]::NewGuid().ToString('N'))
    & (Join-Path $PSScriptRoot 'test-package-runtime.ps1') -ArchivePath $zip -OutputDirectory $smokeRoot
    $smokePath = Join-Path $smokeRoot 'package-runtime-results.json'
    $smoke = Get-Content -LiteralPath $smokePath -Raw | ConvertFrom-Json
    $hash = (Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()
    if ($smoke.sha256 -ne $hash -or @($smoke.results | Where-Object { -not $_.passed }).Count -ne 0) { throw 'ZIP changed after smoke or smoke failed.' }
    [xml]$props = Get-Content Directory.Build.props -Raw
    $version = [string]$props.Project.PropertyGroup.Version
    $name = "SimpleCapGIF-v$version-win-x64.zip"
    if ([IO.Path]::GetFileName($zip) -ne $name) { throw 'Package version/filename mismatch.' }
    $commit = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Could not resolve validated commit.' }
    $finalStatus = @(& git status --porcelain)
    if ($LASTEXITCODE -ne 0) { throw 'Could not read source status after validation.' }
    if ($commit -ne $sourceCommit) { throw 'Source commit changed during validation; discard this qualification.' }
    $dirty = $sourceDirty -or $finalStatus.Count -ne 0
    $delivery = Join-Path $output 'verified-artifact'
    New-Item -ItemType Directory -Path $delivery | Out-Null
    Copy-Item -LiteralPath $zip, $smokePath -Destination $delivery
    [ordered]@{
        schema=1;version=$version;commit=$commit;dirty=$dirty;zip=$name;zipSha256=$hash
        zipBytes=(Get-Item -LiteralPath $zip).Length
        runtimeManifestSha256=(Get-FileHash dependencies/ffmpeg-minimal.json).Hash.ToLowerInvariant()
        checks=@('Release build','non-Soak suite','60-second Soak','actual extracted app conversion','missing/modified runtime rejected')
        hardwareQualification='Not established by this automation; consult manual verification record'
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $delivery 'validation.json') -Encoding utf8
    if ((Get-FileHash -LiteralPath (Join-Path $delivery $name)).Hash.ToLowerInvariant() -ne $hash) { throw 'Artifact copy hash mismatch.' }
    Write-Output $delivery
} finally { Pop-Location }
