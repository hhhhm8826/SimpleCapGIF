[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Use a fresh evidence directory.' }
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null
$root = [IO.Path]::GetFullPath($OutputDirectory)
$restore = Join-Path $PSScriptRoot 'restore-minimal-ffmpeg.ps1'
$results = @()
foreach ($scenario in @('valid-cache', 'missing-binary', 'changed-binary', 'missing-source', 'changed-notice', 'extra-file')) {
    $destination = Join-Path $root $scenario
    $bin = & $restore -DestinationRoot $destination
    switch ($scenario) {
        'missing-binary' { Remove-Item -LiteralPath (Join-Path $bin 'ffprobe.exe') }
        'changed-binary' { [IO.File]::AppendAllText((Join-Path $bin 'ffmpeg.exe'), 'tamper') }
        'missing-source' { $source = Get-ChildItem -LiteralPath (Join-Path $destination 'sources') -File | Select-Object -First 1; Remove-Item -LiteralPath $source.FullName }
        'changed-notice' { [IO.File]::AppendAllText((Join-Path $destination 'LICENSE.txt'), 'tamper') }
        'extra-file' { [IO.File]::WriteAllText((Join-Path $destination 'unexpected.dll'), 'fixture') }
    }
    $errorMessage = $null
    try { $null = & $restore -DestinationRoot $destination } catch { $errorMessage = $_.Exception.Message }
    if ($scenario -eq 'valid-cache') {
        if ($null -ne $errorMessage) { throw $errorMessage }
    } elseif ($null -eq $errorMessage -or $errorMessage -notmatch 'Missing pinned|checksum mismatch|unexpected files') {
        throw "Expected integrity rejection did not occur for $scenario : $errorMessage"
    }
    $results += [ordered]@{ scenario=$scenario;passed=$true;rejection=$errorMessage }
}
$results | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $root 'results.json') -Encoding UTF8
Write-Output 'Minimal artifact restoration: six integrity scenarios passed.'
