# v1.0.0 performance comparison

## Scope and controls

Stage A is tag `v0.3.1`, commit `e3aa199b1a301933346387067385d702b5a70f4a`. The initial worktree was clean. The benchmark harness is additive and does not change the capture or encoder implementations. Stage B must retain A's exact FFmpeg/ffprobe binaries. Stage C changes only the runtime toolchain after B is recorded. No speed or size reduction target has yet been declared achieved.

Environment observed on 2026-09-30 (Asia/Seoul): Windows 11 build 26200, .NET SDK 10.0.302, AMD Radeon RX 9070 XT driver 32.0.31041.1004, reported 3840×2160 at 240 Hz, High performance power plan. A Parsec virtual display driver is also installed. The preceding HDR probe reported DISPLAY1 HDR with a 400-nit SDR white and DISPLAY2 SDR; these settings must be rechecked for actual capture comparisons. No integrated GPU or game benchmark has been exercised.

## Actual published baseline package

- ZIP: `artifacts/verification/v1.0.0/A/SimpleCapGIF-v0.3.1-win-x64.zip`, downloaded from the published release rather than rebuilt.
- ZIP SHA-256: `F19A526F4723A5E3A76B5B346FD84F125C23501F11AFC6EE9AC2360E47B518AD`, matched against GitHub's asset digest.
- ZIP bytes: 164,738,940.
- Executable bytes: 71,897,814.
- FFmpeg bytes: 113,534,976; ffprobe bytes: 113,329,152.
- Full extracted inventory: `artifacts/verification/v1.0.0/A/package-files.json`.
- FFmpeg SHA-256: `E674AA31BC9E6F56F955C7CE87A194A5F949F67545B59F723F155053ACB1269D`.
- ffprobe SHA-256: `AC9BF61F6F6F642E7F655E86FF60C7FE5670EEBD16C18DE3A9BBF81AF03C50DB`.

## Reproducible synthetic encoding experiment

Run the following using the repository-pinned SDK and a fresh result directory:

```powershell
dotnet run --project tools/SimpleCapGIF.Benchmarks/SimpleCapGIF.Benchmarks.csproj -c Release -- artifacts/verification/v1.0.0/A/release/resources/ffmpeg artifacts/verification/v1.0.0/A/release/resources/ffmpeg artifacts/verification/v1.0.0/A/encoding-02
```

The first argument identifies verified runtime tools; the second identifies the fixture generator separately. Each of six scenarios has one excluded warmup followed by three measured runs. Profiles are 800×450, eight seconds, GIF at 10 FPS and WebP at 15 FPS. Inputs are a fixed gray UI, moving `testsrc2` and a deterministic stepped grayscale transition pattern. They are synthetic workloads, not real UI scrolling, video playback, or a game.

`results.json` stores each elapsed time, output size, input/output hashes and actual tool paths/hashes. The timer covers `FfmpegAnimationEncoder.EncodeAsync`, including file verification and final rename. Fixture generation is excluded. No frame capture, GPU timing, child-process CPU/memory, or game frame-time measurement is implied. Runs use unchanged production quality arguments and the actual tools extracted from the published ZIP.

For capture A/B measurements, the forthcoming diagnostic harness must use the same device, display mode, cursor/sample flags, fixture motion, duration and instrumentation on both sides. Record a warmup and at least three runs, including median/range and p95/p99 where observations support them. Timing on CPU around D3D calls is CPU submission/wait time, not GPU execution time. Do not infer capture improvements from this encoding-only experiment.

## Outstanding measurement gates

- Real scrolling/video/game captures, game frame-time median/p95/p99 and integrated-GPU measurements: **미실행**.
- Diagnostic overhead, per-stage capture CPU/readback timing, child-process peaks, high-load and 30-second comparisons: **미실행**.
- Staging-ring benefit and memory budget: not yet measured; no ring adoption decision has been made.
- Stage B/C comparisons and minimal-toolchain size results: not yet implemented/measured.
- Packaged application GUI launch outside the repository: **미실행**; executing its bundled encoders is not a GUI launch test.

## Stage A measured encoding results

Accepted run: `encoding-02`, after baseline tests and Soak completed. `encoding-01` was an exploratory harness run that overlapped baseline work and is excluded from comparisons. Each row excludes its warmup; values are milliseconds. No other agent-launched benchmarks ran concurrently with the accepted run. Background desktop activity was not controlled.

| Scenario | Format | Median ms | Min–max ms | Output bytes |
|---|---|---:|---:|---:|
| scroll | Gif | 410.52 | 406.06–410.69 | 1627705 |
| scroll | WebP | 2092.98 | 2081.95–2111.26 | 1715012 |
| static | Gif | 136.48 | 135.83–136.54 | 3844 |
| static | WebP | 133.56 | 132.86–136.90 | 788 |
| transitions | Gif | 270.96 | 270.75–282.97 | 2879945 |
| transitions | WebP | 836.84 | 836.02–837.66 | 229564 |

Raw evidence SHA-256:

- `build.log`: `1C782EF5439290DD49815EAB5B904BEF8178A32CC9091E1EE9A856DF031D8E8A`.
- `tests.log`: `179C17353923124057146620CFD4D3EF2B9D3121B481DBA4F92D7D5760FC5FC9`.
- `soak.log`: `E296B18BB487C0FB3A7370CDEA1CB2E4B99271E560DB6F972D5CDB15503705D8`.
- `benchmark.log`: `6A7766FB9CF568DF8C02C811C49FA4C50B5582A036C2CAA6AE42C9B80090B705`.
- `encoding-02/results.json`: `749F058FBE103FEF3FC12EC61CC7C9C74441BDA707A565E39A65962E5299A4F2`.
- `package-files.json`: `F61AB09752852BA014DFAA3D604E6480704EBACF043CCE24F9E447443A2F448D`.

## Initial diagnostic overhead experiment

Sequential OFF then ON batches on unchanged production quality/tool hashes; each profile includes one warmup and three measured runs. This experiment measures end-to-end encoder diagnostics only, not capture-stage instrumentation. Batch order and uncontrolled background activity can bias differences; negative differences are noise, not improvements. Additional capture experiments remain required.

| Scenario | Format | OFF median ms | ON median ms | Difference % |
|---|---|---:|---:|---:|
| scroll | Gif | 404.03 | 420.34 | 4.04 |
| scroll | WebP | 2098.44 | 2149.19 | 2.42 |
| static | Gif | 134.28 | 142.49 | 6.11 |
| static | WebP | 127.21 | 144.27 | 13.41 |
| transitions | Gif | 274.96 | 284.32 | 3.41 |
| transitions | WebP | 834.54 | 843.60 | 1.09 |

- `artifacts/verification/v1.0.0/diagnostics/off/results.json`: SHA-256 `B239DFD01C07BA2E0A4FDC5D9CB964F5C2D5914A338FF83297A9D926EF694A72`.
- `artifacts/verification/v1.0.0/diagnostics/on/results.json`: SHA-256 `2577AF6FDE615127B713718204AC3A2D20CB2DBBFC9FF92608E0E1B942998790`.

## Actual HDR desktop A to B-cursor comparison

DISPLAY1, HDR, 150% DPI, app-owned animated WPF fixture, fixed published A toolchain. Four runs per profile; first is warmup. Source timestamps begin before capture initialization, so the visible first frame is approximately 0.2 seconds into the fixture. No game-performance claim is made. Cursor position was not scripted, so composition differences include visibility/position effects; hardware shape-change coverage remains open.

| Profile | Stage | A median total ms/session | B median total ms/session |
|---|---|---:|---:|
| hdr800 | MapWait | 51.920 | 43.040 |
| hdr800 | Cursor | 22.044 | 0.186 |
| hdr800 | Sample | 6.710 | 6.667 |
| hdr800 | PipeWrite | 19.942 | 20.376 |
| hdr800 | A stop-to-saved (median; range) | 901.01 (894.09–909.99) | — |
| hdr800 | B-cursor stop-to-saved (median; range) | 887.00 (873.32–903.16) | — |
| hdr720 | MapWait | 114.310 | 112.048 |
| hdr720 | Cursor | 40.692 | 0.100 |
| hdr720 | Sample | 8.611 | 7.031 |
| hdr720 | PipeWrite | 94.648 | 89.479 |
| hdr720 | A stop-to-saved (median; range) | 3037.40 (2993.47–3162.70) | — |
| hdr720 | B-cursor stop-to-saved (median; range) | 2952.70 (2935.64–3023.58) | — |

Diagnostic totals include startup/settling acquisitions; no GPU execution time is reported. Output frame counts were 121 and 241 respectively, including the existing extra end frame; G100-03 must address stop/timeline policy. B-cursor 720p decoded frame at three seconds was visually checked and showed the intended changing fixture. Map waits remain sub-millisecond on average; no ring benefit is proven.

- `artifacts/verification/v1.0.0/A/hdr800/desktop-results.json`: SHA-256 `6F04966A878A81BDD1BAD0B0A95252EB5C5923036E9FFE25C279F60B8B116939`.
- `artifacts/verification/v1.0.0/A/hdr720/desktop-results.json`: SHA-256 `A9122FF0C5A990ED376388CDCDEF961C22DF7FB191B82985F4AD74C2E5A6828E`.
- `artifacts/verification/v1.0.0/B-cursor/hdr800/desktop-results.json`: SHA-256 `1B7A09183CB429710A8B2C20AD5B29E84CC9BC93585CD9F9D991F77404762155`.
- `artifacts/verification/v1.0.0/B-cursor/hdr720/desktop-results.json`: SHA-256 `44C94DF7036D3B3BD291EEB5FECD13F91AC11D7468D77C8F7CC53639B2D97833`.

## Post-time-grid HDR measurement

Same display/quality/A runtime tools, one warmup plus three measurements. Diagnostic recording now includes the bounded recent-frame ring, so instrumentation is not identical to the earlier A/B-cursor runs. Measurements precede the cancellation-only worker teardown fix. No overall speed improvement is established.

| Profile | Stop-to-saved median (range), ms | Startup median, ms | FFV1 finalization median, ms | Frames / requested seconds |
|---|---:|---:|---:|---:|
| hdr800 | 916.91 (906.99–949.31) | 229.64 | 28.54 | 121 / 8 |
| hdr720 | 3039.64 (3028.09–3117.07) | 233.54 | 32.58 | 241 / 8 |

Actual stop timestamps were 8.011–8.023 seconds, so the ceiling-based output grid requires 121/241 frames. Zero or one held frame per run completed the grid; no acquired post-stop scene is appended. The deterministic frame-ID test separately checks intermediate event PTS, not only duration. Decoded `B-timeline/hdr720/check.png` at three seconds shows the expected fixture (visible fixture clock 3.245 seconds includes startup).

Median stage totals (800 / 720, ms): MapWait 45.075 / 107.356; cursor 0.0487 / 0.0888; sample 6.5888 / 6.8324; pipe write 23.349 / 97.141. Sampled app private-byte peaks ranged 189,800,448–205,029,376 / 203,194,368–209,354,752; FFV1 child peaks 55,263,232–55,316,480 / 111,726,592–111,792,128. These include the WPF harness and runtime/GC, and are observations rather than strict memory ceilings or app-only production measurements. The existing one-minute synthetic Soak passed; real long-duration/game/integrated-GPU coverage remains unrun.

- `artifacts/verification/v1.0.0/B-timeline/hdr800/output/desktop-results.json`: SHA-256 `92873F10295B3787A5E6763485D7C7F0F0B562DA75035509269C39FEB6F1F9DF`.
- `artifacts/verification/v1.0.0/B-timeline/hdr720/output/desktop-results.json`: SHA-256 `1F19CCC464C8496082DD90D571E3E04D96391849D68F848AAD10C3CFB7CBD52C`.

JSON timing is authoritative; console output evaluates the same running timer after writing JSON and is approximately one millisecond later.