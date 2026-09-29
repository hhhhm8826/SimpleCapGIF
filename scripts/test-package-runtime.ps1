#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ArchivePath,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$archive = (Resolve-Path -LiteralPath $ArchivePath).Path
$root = [IO.Path]::GetFullPath($OutputDirectory)
$repo = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot)).TrimEnd('\') + '\'
if ($root.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) { throw 'Package smoke output must be outside the repository.' }
if (Test-Path -LiteralPath $root) { throw 'Use a fresh package smoke directory.' }
New-Item -ItemType Directory -Path $root | Out-Null
$app = Join-Path $root 'app'
Expand-Archive -LiteralPath $archive -DestinationPath $app
$runtime = Join-Path $app 'resources/ffmpeg'
# Verify both directory-move targets stay within this newly created test root.
foreach ($target in @($runtime, (Join-Path $root 'backup'))) {
    if (-not [IO.Path]::GetFullPath($target).StartsWith($root.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe package smoke target.' }
}
$manifest = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'dependencies/ffmpeg-minimal.json') -Raw | ConvertFrom-Json
foreach ($name in @('ffmpeg.exe', 'ffprobe.exe')) {
    if ((Get-FileHash -LiteralPath (Join-Path $runtime $name)).Hash.ToLowerInvariant() -ne $manifest.outputs.$name.sha256) { throw "Packaged binary mismatch: $name" }
}
foreach ($source in $manifest.sources) {
    if ((Get-FileHash -LiteralPath (Join-Path $runtime ('sources/' + $source.archive))).Hash.ToLowerInvariant() -ne $source.sha256) { throw 'Packaged corresponding source mismatch.' }
}
$cwd = Join-Path $root 'external-cwd'
New-Item -ItemType Directory -Path $cwd | Out-Null
# Known-good decoys in CWD/PATH/environment must not rescue a broken package.
Copy-Item -LiteralPath (Join-Path $runtime 'ffmpeg.exe'), (Join-Path $runtime 'ffprobe.exe') -Destination $cwd
$results = @()
foreach ($scenario in @('valid', 'missing-probe', 'modified-encoder', 'missing-runtime')) {
    $probe = Join-Path $runtime 'ffprobe.exe'
    $encoder = Join-Path $runtime 'ffmpeg.exe'
    $backup = Join-Path $root 'backup'
    switch ($scenario) {
        'missing-probe' { Move-Item -LiteralPath $probe -Destination $backup }
        'modified-encoder' { Copy-Item -LiteralPath $encoder -Destination $backup; [IO.File]::AppendAllText($encoder, 'tampered') }
        'missing-runtime' { Move-Item -LiteralPath $runtime -Destination $backup }
    }
    try {
        $evidence = Join-Path $root $scenario
        $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $app 'SimpleCapGIF.exe'))
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $start.WorkingDirectory = $cwd
        $start.ArgumentList.Add('--runtime-smoke')
        $start.ArgumentList.Add($evidence)
        $start.Environment.Remove('SIMPLECAPGIF_FFMPEG_ROOT') | Out-Null
        $start.Environment['PATH'] = Join-Path $env:SystemRoot 'System32'
        if ($scenario -ne 'valid') {
            $start.Environment['SIMPLECAPGIF_FFMPEG_ROOT'] = $cwd
            $start.Environment['PATH'] = $cwd + ';' + $start.Environment['PATH']
        }
        $process = [Diagnostics.Process]::Start($start)
        try {
            if (-not $process.WaitForExit(90000)) { $process.Kill($true); $process.WaitForExit(); throw "Packaged app timed out: $scenario" }
            $exitCode = $process.ExitCode
        } finally { $process.Dispose() }
        $report = Get-Content -LiteralPath (Join-Path $evidence 'result.json') -Raw | ConvertFrom-Json
        if ($scenario -eq 'valid') {
            if ($exitCode -ne 0 -or -not $report.success -or $report.runtimeRoot -ne $runtime) { throw 'Packaged app conversion failed or used unexpected tools.' }
            if ($report.ffmpegSha256 -ne $manifest.outputs.'ffmpeg.exe'.sha256 -or $report.ffprobeSha256 -ne $manifest.outputs.'ffprobe.exe'.sha256) { throw 'Unexpected executed runtime hashes.' }
        } else {
            $expectedError = if ($scenario -eq 'modified-encoder') { 'System.IO.InvalidDataException' } else { 'System.IO.FileNotFoundException' }
            if ($exitCode -ne 1 -or $report.success -or $report.error -ne $expectedError) { throw "Wrong failure contract: $scenario" }
            if (Test-Path -LiteralPath (Join-Path $evidence 'result.gif')) { throw 'Broken package reported an output.' }
        }
        $results += [ordered]@{scenario=$scenario;exitCode=$exitCode;report=$report;passed=$true}
    } finally {
        switch ($scenario) {
            'missing-probe' { Move-Item -LiteralPath $backup -Destination $probe }
            'modified-encoder' { Copy-Item -LiteralPath $backup -Destination $encoder -Force; Remove-Item -LiteralPath $backup }
            'missing-runtime' { Move-Item -LiteralPath $backup -Destination $runtime }
        }
    }
}
[ordered]@{archive=$archive;sha256=(Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant();bytes=(Get-Item -LiteralPath $archive).Length;scope='Actual extracted app, synthetic conversion; not desktop capture or clean-machine proof';results=$results} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $root 'package-runtime-results.json') -Encoding utf8
Write-Output (Join-Path $root 'package-runtime-results.json')
