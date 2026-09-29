[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CandidateRoot,
    [Parameter(Mandatory)][string]$ReferenceRoot,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$manifest = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'dependencies/ffmpeg-minimal.json') -Raw | ConvertFrom-Json
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Use a fresh smoke-test output directory.' }
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$candidate = Join-Path (Resolve-Path -LiteralPath $CandidateRoot).Path 'ffmpeg.exe'
$probe = Join-Path (Resolve-Path -LiteralPath $CandidateRoot).Path 'ffprobe.exe'
$reference = Join-Path (Resolve-Path -LiteralPath $ReferenceRoot).Path 'ffmpeg.exe'
if ((Get-FileHash -LiteralPath $reference).Hash.ToLowerInvariant() -ne 'e674aa31bc9e6f56f955c7ce87a194a5f949f67545b59f723f155053acb1269d') { throw 'Reference tool must be the fixed v0.3.1 FFmpeg.' }
function Invoke-Checked([string]$Executable, [string[]]$Arguments) {
    $result = (& $Executable @Arguments 2>&1 | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "$Executable failed: $result" }
    return $result
}
$version = Invoke-Checked $candidate @('-version')
if ($version -notmatch [regex]::Escape($manifest.ffmpegSourceVersion)) { throw 'Candidate source version does not match the pinned manifest.' }
if ($version -match '--enable-gpl|--enable-nonfree|--enable-libx264|--enable-libx265') { throw 'Forbidden configuration.' }
if ($version -notmatch '--enable-libwebp' -or $version -notmatch '--disable-autodetect') { throw 'Unexpected candidate configuration.' }
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'version.txt'), $version)
# Ten deterministic BGRA frames. Fixture generation needs no FFmpeg test filters.
$raw = Join-Path $OutputDirectory 'fixture.bgra'
$pixels = [byte[]]::new(64 * 32 * 4 * 10)
for ($frame = 0; $frame -lt 10; $frame++) {
    for ($y = 0; $y -lt 32; $y++) {
        for ($x = 0; $x -lt 64; $x++) {
            $offset = (($frame * 32 + $y) * 64 + $x) * 4
            $pixels[$offset] = [byte](($x * 3 + $frame * 17) % 256)
            $pixels[$offset + 1] = [byte](($y * 7 + $frame * 9) % 256)
            $pixels[$offset + 2] = [byte](($x + $y + $frame * 21) % 256)
            $pixels[$offset + 3] = 255
        }
    }
}
[IO.File]::WriteAllBytes($raw, $pixels)
$video = Join-Path $OutputDirectory 'capture.mkv'
$null = Invoke-Checked $candidate @('-v','error','-f','rawvideo','-pixel_format','bgra','-video_size','64x32','-framerate','10','-i',$raw,'-an','-c:v','ffv1','-level','3',$video)
$decoded = Join-Path $OutputDirectory 'decoded.bgra'
$null = Invoke-Checked $reference @('-v','error','-i',$video,'-f','rawvideo','-pix_fmt','bgra',$decoded)
if ((Get-FileHash $raw).Hash -ne (Get-FileHash $decoded).Hash) { throw 'FFV1 decoded pixels differ.' }
$rows = @()
foreach ($format in @('gif','webp')) {
    $encoding = if ($format -eq 'gif') {
        @('-filter_complex','[0:v]settb=AVTB,setpts=PTS,split[a][b];[a]palettegen=max_colors=192:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle','-loop','0','-fps_mode','passthrough')
    } else {
        @('-vf','settb=AVTB,setpts=PTS','-an','-c:v','libwebp_anim','-lossless','0','-quality','75','-compression_level','4','-loop','0','-fps_mode','passthrough')
    }
    foreach ($tool in @(@{Name='candidate';Path=$candidate},@{Name='reference';Path=$reference})) {
        $path = Join-Path $OutputDirectory ($tool.Name+'.'+$format)
        $null = Invoke-Checked $tool.Path (@('-v','error','-i',$video) + $encoding + @($path))
        if ((Get-Item $path).Length -eq 0) { throw 'Empty animation.' }
        if ($format -eq 'gif') {
            $json = Invoke-Checked $probe @('-v','error','-count_frames','-select_streams','v:0','-show_entries','stream=codec_name,nb_read_frames:format=duration','-of','json',$path)
            $metadata = $json | ConvertFrom-Json
            if ($metadata.streams[0].codec_name -ne 'gif' -or $metadata.streams[0].nb_read_frames -ne '10' -or [Math]::Abs([double]$metadata.format.duration - 1) -gt 0.02) { throw 'GIF timeline mismatch.' }
        }
        $rows += [ordered]@{ tool=$tool.Name;format=$format;bytes=(Get-Item $path).Length;sha256=(Get-FileHash $path).Hash }
    }
}
$report = [ordered]@{
    scope='Candidate CLI smoke only; WebP timeline/normalization, lossy visual comparison and packaged production verification still required.'
    ffv1PixelEquality=$true
    ffmpegSha256=(Get-FileHash $candidate).Hash
    ffprobeSha256=(Get-FileHash $probe).Hash
    referenceSha256=(Get-FileHash $reference).Hash
    outputs=$rows
}
$null = Invoke-Checked $candidate @('-v','error','-i',$video,'-frames:v','1','-an','-c:v','libwebp_anim','-lossless','0','-quality','75','-compression_level','4', (Join-Path $OutputDirectory 'candidate-static.webp'))
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'smoke-results.json') -Encoding utf8
$report | ConvertTo-Json -Depth 6
