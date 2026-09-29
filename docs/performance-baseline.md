# v1.0.0 performance comparison

이 문서는 단계별 측정 기록이다. 초반의 pending/미실행은 당시 상태이며, 최신 결과는 아래 RC·B/C 비교 절을 따른다. 실제 게임·내장 GPU 및 전체 하드웨어 매트릭스는 여전히 미실행이다.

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
## Minimal runtime lifetime and high-load observations

These are synthetic source qualification runs, not a B-to-C speed comparison or a GPU/game measurement. Production scheduler, estimator, FFV1, encoder, verification and cleanup are used. Quality, FPS and dimensions were not reduced.

- Twenty consecutive one-second 800x450/15 FPS recordings alternating GIF/WebP passed after the GIF stop-tail correction. Post-disposal app private bytes ranged 18,251,776–30,601,216; handles 298–313; maximum temporary capture 3,706,916 bytes. Every session directory and runtime child was gone after disposal. `C-minimal/stress-02/results.json` SHA-256: 5ABB00B2579E731304CF9EC3DE70D31337194DF9E86A4CEF57AA77CDF314097D.
- The following 30-second GIF attempt hit the five-minute diagnostic watchdog. It is a failed run, retained in stress-02; it is not counted as high-load success.
- Focused retry stress-high-01 used a fifteen-minute diagnostic watchdog and completed both formats. Capture: 1280x720, 30 FPS, 901 frames, actual stop 30.0172879 seconds, FFV1 temporary file 532,951,061 bytes. No session directory or child process remained after disposal.

| Output | Encode + production verification | Output bytes |
|---|---:|---:|
| WebP | 48,976.42 ms | 39,808,278 |
| GIF | 567,211.90 ms | 193,326,810 |

Maximum sampled process private bytes across this high-load run: app 278,794,240; FFV1 106,582,016; final-encoding FFmpeg 4,624,769,024; ffprobe 6,520,832. Peak sampled handles respectively 313, 275, 360, 91. Sampling is every 100 ms and can miss brief peaks. App post-disposal private bytes were 278,765,568 with 199,186,488 managed bytes before any forced GC; no forced GC was used. The final encoder's memory/latency cost is substantial and is not bounded by the application's small queues. Completion with cleanup is not proof of low memory use or acceptable interactive latency.

Results: `artifacts/verification/v1.0.0/C-minimal/stress-high-01/results.json`, SHA-256 796473A9CA09BD221082019AC41C6AAF4644E00A5845BEC5FAA3F9FC85D312C8; resource-summary.json and per-operation diagnostics alongside it. These observations do not establish a performance improvement; matched B-to-C measurements remain required. The 30 MB requirement applies to the specified eight-second baseline fixtures, not this longer high-change input.

## Matched B-to-C encoder comparison

One warmup plus three measured repetitions per tool/profile, alternating B/C order on each repetition. Both sides execute the same current production encoder and stop-tail correction with time-grid sessions, diagnostics off, the exact same existing A/encoding-02 MKV bytes, dimensions/FPS/eight-second duration and quality. Hash-pinned reference and minimal toolchains are verified before running. This measures encoding + production verification + rename, not desktop capture or game frame times. GCC also changes (15.2.0 reference vs Ubuntu MinGW 13.2.0 minimal), so differences cannot be attributed solely to deleting components.

| Profile | B median ms (min–max) | C median ms (min–max) | C vs B |
|---|---:|---:|---:|
| static GIF | 149.66 (139.77–150.18) | 117.73 (116.32–118.43) | -21.33% |
| static WebP | 175.44 (151.13–184.72) | 131.98 (128.15–134.38) | -24.77% |
| scroll GIF | 426.76 (424.65–552.06) | 461.48 (428.49–481.47) | +8.13% |
| scroll WebP | 2175.46 (2158.00–2222.01) | 2088.36 (1939.30–2097.37) | -4.00% |
| transitions GIF | 296.87 (290.09–345.87) | 286.11 (255.00–296.18) | -3.62% |
| transitions WebP | 904.61 (847.77–953.13) | 822.68 (761.91–888.73) | -9.06% |

Every output passed production verification. Within each profile, all eight B/C outputs (including warmups) have the same byte hash and size, providing exact output equality on these six fixtures. This does not establish universal visual quality or performance. Report the slower scroll GIF and overlapping ranges alongside improvements; no overall game/capture-speed claim is made.

Evidence: artifacts/verification/v1.0.0/C-minimal/compare-01/results.json, SHA-256 B45608DEB9A9BE8EF331D9B9D4CE31A170F5F9E49BF7DC86602D5B424D18A8AC; summary.json and comparison-build-01.log. Reference access is explicit and internal to benchmark/test callers; ordinary app resolution still only accepts the minimal manifest and cannot fall back to reference binaries.

## Current-code B/C HDR desktop comparison — 2026-09-30

Same current capture/encoder code (including GIF stop-tail correction), pinned full B versus minimal C, WebP, eight seconds, one warmup plus three measurements. RX 9070 XT / driver 32.0.31041.1004, Windows 11 build 26200, DISPLAY1 HDR 3840×2160 at 240 Hz and 150% DPI, high-performance power plan; cursor and sampling enabled, diagnostics enabled on both. This captures an owned moving WPF fixture through actual DXGI, not a game. Compiler differences remain as documented above.

The first B800 batch in `C-minimal/desktop-compare-01` contained a 73-frame/4.8666666-second partial result. Its original benchmark returned zero despite the short recording: **that batch is not a valid complete performance comparison**. Exact interruption reason was not serialized by that version, so it cannot be reconstructed confidently. Its raw `summary.json` includes the short run and must not be used to claim improvement. Evidence remains untouched. The benchmark now records StopReason/completeness and fails after preserving evidence if duration or completion differs from the requested profile. `desktop-compare-02` reran both 800×450 tools; all warmup/measured runs completed with StopReason=Completed.

| Profile | B stop→saved median (range), ms | C median (range), ms | C median difference |
|---|---:|---:|---:|
| 800×450, 15 FPS | 878.74 (867.76–888.74) | 791.48 (781.88–795.29) | -9.93% |
| 1280×720, 30 FPS | 2829.94 (2827.66–2899.48) | 2645.80 (2598.92–2691.88) | -6.51% |

All measured 800 profiles had 121 frames and 8.0017–8.0157 seconds; 720 profiles had 241 frames and 8.0024–8.0222 seconds. Each output passed the production WebP verifier. Independent full-tool decoding of C720/run-1 showed the expected fixture text/background/orange moving block in the correct region; this is visual region confirmation, not a colorimetric HDR-quality score or every-frame comparison. Unlike the fixed-input encoding experiment, these live captures have different pixels/timing and are not claimed byte-identical. Batch order was B800→C800, then C720→B720 in the first attempt; the 800 retry was B→C. Three runs and one GPU cannot establish universal speed gains.

Sampled private peaks across all operations including warmup (bytes): app B800/C800 166,588,416/170,344,448; B720/C720 173,903,872/176,197,632. Final/sample FFmpeg B800/C800 70,983,680/52,211,712; B720/C720 137,560,064/123,969,536. FFV1 B800/C800 55,545,856/40,849,408; B720/C720 111,779,840/97,095,680. These 100-ms sampled peaks are not hard memory bounds and the app also hosts the WPF fixture.

Qualified evidence: `artifacts/verification/v1.0.0/C-minimal/desktop-compare-02/qualified-summary.json`, SHA-256 `cd75b831f1760c88a36662ad32e71bfa3e9315f79e14f5144660ed1921dff1f6`; includes original result hashes, exact tool hashes/paths and resource peaks. The 720 records remain in desktop-compare-01; the retry does not replace them. Game frame-times and integrated-GPU comparisons remain unrun.
## Final clean-commit RC qualification — 2026-09-30

Candidate commit: `62197f64ce7db0f0b534df14a64eb5b77850e89a`, dirty=false before and after the shared validation run. `artifacts/verification/v1.0.0/rc-validation-final/verified-artifact/validation.json` records the exact tested ZIP and runtime manifest. Unified execution session 47010 terminated successfully; no validation remains running.

- Release build: zero warnings/errors. Core 136 + integration 132 non-Soak passed with zero skips/failures; 60-second Soak 1 passed. Logs: rc-validation-final/{build,tests,soak}.log.
- Actual extracted executable from an external CWD: successful FFV1/GIF/WebP conversion/verification and missing ffprobe, modified encoder, missing runtime-folder failure cases all passed. Evidence: verified-artifact/package-runtime-results.json. Good CWD/PATH/environment decoys did not bypass bundled-tool checks. This is not clean-Windows or interactive desktop proof.
- ZIP `SimpleCapGIF-v1.0.0-rc.1-win-x64.zip`: **92,397,780 bytes**, SHA-256 **2341f5331727d3c8f5610800333d904df2dc56a66aa420c34737c3ac5e972ec5**. The copied delivery ZIP was independently rehashed and matches the tested package. Manifest SHA-256: 71264e2b9308e8944e8ff02bef01cbcb34531b81b7f64890e9753da0f5cb2423.
- Extracted inventory: app 71,902,185 bytes; user docs/images 1,675,689; runtime executables 9,130,496; source/notices/rebuild/manifest 20,955,802; total **103,664,172 bytes**, 23 files. Full inventory in rc-validation-final/inventory.json. ZIP is about 43.91% below the published v0.3.1 baseline and within the 100,000,000-byte target; tool sum is within 12,000,000 bytes. No runtime component was removed from verification to meet the targets.
- Independent Pillow/libwebp decode of six fixed B/C outputs passed all frame/pixel/timeline comparisons: GIF 80 frames/8000 ms each, static WebP 1/8000, scroll WebP 120/7999, transitions WebP 40/7999. Decoder libwebp 1.3.2; exact Pillow version and every decoded frame hash are in C-minimal/independent-decode-01/results.json (SHA-256 af9fdea7486026a2ef4f5b74558f9eae7ab808ac1f6f0faaab069bb3477bc92b). Inspected decoded middle frames of scroll/transitions WebP. This verifies these outputs; it is not a perceptual quality score against every source or hardware capture proof.
- Read-only final GPU inventory found AMD Radeon RX 9070 XT and Parsec Virtual Display Adapter only; no integrated GPU is available to this session. Inventory is final-gpu-inventory.json. Requested the user's game/reproducible scene and availability of another integrated-GPU Windows PC; no result is presumed.
- Source changes are separately committed: capture/recovery 880360d, GIF tail a4f5e7b, minimal/runtime qualification cd1d9a1, progress/cancel 2cfcb9a, RC/CI/docs 62197f6. This result-record update changes only repository documentation and does not rebuild or relabel the qualified candidate.
- Remaining release blockers: game frame-time/window/borderless/exclusive runs, integrated GPU, full display/cursor/native GUI and physical-failure matrix, clean Windows 10/11, hosted CI execution. No tag, push, dispatch or GitHub Release. Full goal remains active and is not claimed complete.
## Cancellation audit candidate — completed qualification

- First `rc-validation-cancel-final` execution lost its tool session (37867). A fresh process inventory showed no corresponding live validator/test/FFmpeg process. Build/Core 136/integration 134 logs passed, but Soak had no terminal result and no ZIP was produced. Recorded it as incomplete in interruption.json; did not infer success or restart on a mere polling timeout.
- A fresh shared run `rc-validation-cancel-retry` completed on clean commit **c2ae27155f26005fbbbae5a8e1cee57578a6724f** (cancellation implementation 00447a0, documentation path correction c2ae271). Release build had zero warnings/errors; Core 136 + integration 134 + Soak 1 passed with zero failures/skips. Actual extracted app success and three missing/modified-runtime scenarios passed. Session 13118 is terminal with exit code zero.
- Replacement RC ZIP: **92,397,907 bytes**, SHA-256 **8d6b767450f198cf3fd2f9196baa715a6dfdb3f8351fd0522d8df1f4b422d52f**. Exact evidence: artifacts/verification/v1.0.0/rc-validation-cancel-retry/verified-artifact/{validation,package-runtime-results}.json. Rehashed the delivered ZIP and checked both reports agree; source dirty=false. Extracted app 71,902,298 bytes; total 103,664,285 bytes. Runtime/source/docs contents and manifest remain pinned as before. Inventory is rc-validation-cancel-retry/inventory.json.
- Official actionlint 1.7.12 archive SHA-256 6e7241b51e6817ea6a047693d8e6fed13b31819c9a0dd6c5a726e1592d22f6e9 was checked against the GitHub release asset digest before running it. All four workflow YAML/type/expression checks passed (actionlint-01.json/log). This supersedes the earlier unavailable YAML-parser limitation, but hosted CI is still unrun. Nothing was dispatched or published.
- Audit also confirmed capture checks its temporary drive at startup/periodically and the encoder checks the final destination drive; diagnostic cursor/sample switches are opt-in and do not mutate preferences. Marked these implementation items checked, without claiming real full-disk or complete hardware on/off measurements.
- Earlier B/C performance and independent decode measurements describe the preceding encoder revision; they are not newly measured timing results for this cancellation fix. No new speed improvement is claimed. The earlier candidate ZIPs and failures remain preserved. Remaining game/GPU/native-GUI/physical-fault/clean-machine requirements still prevent full goal completion.