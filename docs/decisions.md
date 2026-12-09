# Decisions

## 2026-09-30 — minimal runtime and final save qualification

Replace the full runtime with the pinned minimal artifact and keep full tools only for fixtures and explicit internal reference comparisons. The embedded minimal manifest governs restore, runtime hashes and packaging; missing or modified bundled tools fail without CWD/PATH/environment fallback. Ship matching source archives, notices and rebuild inputs. The older full-runtime distribution decision below is historical. The FFmpeg source commit remains fixed, but the compiler changed from GCC 15.2.0 to MinGW 13.2.0; measured differences cannot be attributed solely to component removal. Bit-identical reproduction remains untested.

For time-grid GIFs, set only the final frame delay to the remaining stop interval, with a two-centisecond minimum required by the pinned demuxer. Keep preceding PTS and existing verifier tolerances unchanged. The repeated-session test exposed the previous tail error; GIF/WebP regression cases now cover every supported FPS. Legacy non-grid sessions retain their existing timing behavior.

Show saving/converting/verifying stages without invented percentages. Completion follows verification and final rename. Attempt identities invalidate queued progress after cancel, retry or session changes; explicit encoding cancel remains available. Long GIF work is not declared failed merely because it is slow: the 30-second high-change diagnostic needed 567.21 seconds and about 4.62 GB sampled FFmpeg private memory.

Local and CI validation use the same script and retain the exact tested ZIP with commit/hash evidence. Publication requires separate manual approval, an existing matching tag, a clean source state and the validated artifact. Prereleases cannot become stable latest. The workflow has not been run on GitHub and the required hardware matrix remains open.

## 2026-09-30 — failed-save recovery lifetime

Treat user cancel and system interruption separately. A stopped system-failure capture may close FFV1 with EOF, then decode/count/validate the intermediate within ten seconds before encoding a partial result. Its duration is the submitted frame count on the output grid, excluding the stall and finalization time. Never label a corrupt/nonzero-exit intermediate as recovered.

Keep only the current failed save in the toolbar: retry, choose folder, or discard. A verified intermediate remains leased while active. On close, retain metadata-backed sessions for up to 24 hours, with inactive storage capped at three sessions and 16 GiB total; evict older inactive sessions first. Active leases are never evicted. If metadata cannot be written or one session exceeds the byte cap, offer retry while open and explicitly report that closing cannot retain it. Explicit cancel deletes current temporary data while preserving earlier successful outputs. A recovery-history manager and automatic startup restoration are outside scope.

## 2026-09-30 — time-grid capture and D3D ownership

One synchronous LongRunning worker creates, calls and disposes the DXGI source and immediate context. It may block on cancelable pipe writes; no continuation migrates its D3D work onto arbitrary pool threads. There is no producer/writer queue and no staging ring. Source pixels and one output frame remain owned until the write completes. Live managed pixel storage is approximately 8×outputWidth×outputHeight bytes plus at most 1 MiB retained pointer data and 10,240,000 bytes for estimation samples (excluding GC-pending objects). Application-created textures cost approximately 8 bytes/output pixel on SDR and 20 on HDR; borrowed full-monitor DXGI surfaces and driver allocations are additional and are not claimed to fit that application allocation budget.

The monotonic capture clock starts after initial-frame settling. Submit the first valid image before StartAsync completes. Each output index occupies index/FPS. If acquisition or writing falls behind, hold the last submitted image for missing past slots before adding the current sample at floor(elapsed×FPS); this quantizes an observed event by less than one output-frame interval. Catch-up is capped at half a second; longer stalls fail safely rather than allocating a queue or catching up indefinitely. Duplicate slots do not inflate the measured capture-tick throughput. G100-04 must recover valid output after system failure.

Stop records its own monotonic timestamp and wakes the worker. Recheck stop after waiting and acquisition; discard an acquisition that crosses stop. The final slot count is ceil(stopElapsed×FPS), with a minimum of one already submitted frame. Fill only a bounded tail from the last pre-stop output; finalization time is not added to the movie. Time-grid sessions use unchanged PTS in final encoding, while legacy/synthetic non-grid sessions retain their existing duration-scale contract. Existing GIF/WebP timeline tolerances are unchanged.

Actual rotated-output testing revealed that the previous 90°/270° crop transformations and stream rotations were reversed. The corrected inverse mapping selects the physical region and the corresponding forward video rotation restores its orientation. An actual portrait monitor with negative desktop coordinates and 150% DPI produced the expected fixture after this correction; other hardware/orientations still require validation.
## 2026-09-30 — v1.0.0 measured capture work

Keep the published v0.3.1 FFmpeg/ffprobe pair fixed while changing capture. The initial RX 9070 XT HDR synthetic benchmark shows sub-millisecond average Map waits at 800×450/15 FPS and 1280×720/30 FPS; it does not establish a useful staging-ring benefit. Keep the simpler immediate readback path unless later workloads supply evidence for a ring. Improve cursor correctness and redundant sample copying independently of that decision.

Cache DXGI pointer shapes from metadata notifications, not HCURSOR handles. A hidden separate pointer may already be embedded in the desktop image; do not draw another one. DXGI pointer coordinates already locate the shape's top-left; the hotspot is informational. Restore the uncomposited desktop before each output frame to avoid alpha/XOR accumulation on timeouts. IncludeCursor=false disables only additional composition. [Microsoft Desktop Duplication pointer contract](https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/desktop-dup-api).

Retain immutable downscaled sample references instead of deep-copying snapshots. Bound live sample payload by 25 × 320 × 320 × 4 bytes including the transient incoming array; no pooled buffer is returned while an encoder owns it. Measurements, unsuccessful fixture attempts and unresolved rotated-output capture are recorded in performance-baseline.md and codex-execution-v1.0.0.md.
## 2026-09-29 — v0.3.1 persistence and repeat recording

Persist one custom region using the monitor device-interface identity and relative physical pixels. Unknown or ambiguous identities fall back to the cursor/primary monitor. Keep the old size field for backward reading. In-process settings writes use frozen snapshots and one ordered queue per path. Cross-process policy is last successful atomic replacement wins, using unique process/GUID temporary files without deleting another writer's temporary data.

Keep the five-second completion message but allow immediate Record/countdown from Completed. Successful output is independent of clipboard and settings failures. Retain only the latest successful result in memory. Clipboard retries stop when another operation has changed the sequence number; the sequence comparison and replacement occur under the native clipboard lock. See [Microsoft clipboard guidance](https://learn.microsoft.com/en-us/windows/win32/dataxchg/using-the-clipboard).

F12 is not registered, including as the cancel key, because [Microsoft reserves it for debuggers](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey). Existing F12 settings attempt Ctrl+Shift+R; cancel attempts Ctrl+Shift+F11. Neither is assumed conflict-free. Registration failure is nonmodal and preserves usable recording controls.

## 2026-07-27 — Shared localization resources

All visible UI, accessibility, progress, error, and exception strings live in `SimpleCapGIF.Localization`. English is the neutral fallback. A startup resolver maps Windows UI-culture variants to nine supported cultures without changing regional number/date formatting. This avoids duplicated resource sets across App, Core, and Windows and keeps messages consistent when lower-layer exceptions reach the UI.

## 2026-07-27 — Documentation split

`README.md` is English user documentation and `README.ko-KR.md` is its Korean counterpart. `DEVELOPMENT.md` is the English contributor entry point and links detailed English documents under `docs`. Portable packages contain user documentation and legal notices only; developer documents remain in the repository.

## 2026-07-27 — FFmpeg distribution

Use the pinned BtbN `win64-lgpl` FFmpeg 8.1 build. Scripts and runtime verification reject unexpected hashes and GPL/nonfree/x264/x265 flags. Do not use a moving `latest` URL because it is not reproducible.

## 2026-07-27 — Animated WebP verification

The bundled FFmpeg native WebP decoder does not read `ANIM/ANMF`. Verification therefore parses RIFF chunks, loop count, frame count, and frame durations directly instead of relying on ffprobe decoding.

## 2026-07-27 — Static WebP timeline

libwebp may optimize fully identical frames into one still WebP. To preserve the v0.1.0 duration and infinite-loop contract, reuse that compressed frame bitstream in a minimal explicit `ANIM/ANMF` timeline. Do not introduce artificial pixel changes. A lower output frame count is valid when identical frames were coalesced and the duration matches.

## 2026-07-27 — Decimal megabytes

UI values use 1 MB = 1,000,000 bytes. The warning boundary is exactly 30,000,000 bytes.

## 2026-07-27 — Size estimate fixed and variable costs

Do not scale the whole low-resolution sample linearly by recording duration. Encode one frame separately to isolate the initial frame/container cost and scale only later bytes by time. Update actual-output calibration relative to the current coefficient so an already accurate coefficient does not drift back toward 1.0.

## 2026-07-27 — Settings recovery

Unreadable or malformed `settings.json` files recover to defaults instead of blocking startup. Writes complete in a temporary file in the same directory before replacement.

## 2026-07-27 — GPU resize and rotated outputs

Crop, resize, and inverse monitor rotation in the D3D11 video processor rather than scaling Desktop Duplication pixels on the CPU. Exclude first GPU-processor initialization from FPS lateness checks and start frame scheduling after the stabilized first frame.

## 2026-07-27 — Independent capture overlays

Keep the selection/recording border and settings toolbar as separate top-level HWNDs. Refuse to record unless `WDA_EXCLUDEFROMCAPTURE` succeeds for both.

## 2026-07-27 — Deterministic lifetime testing

Keep real DXGI and cursor implementations as defaults, but allow integration tests to inject a synthetic frame source and no-cursor compositor. The 60-second test uses a real FFmpeg FFV1 process and frame scheduler to detect unbounded queues or managed-memory growth.

## 2026-12-09 — FFmpeg pipe readers stay off the thread pool

Drain FFmpeg stdout/stderr on dedicated threads while recording and estimating size. Asynchronous reads on these pipes block pool workers until FFmpeg exits; with few cores that delayed the first frame write by 0.7-0.8 seconds and ended recordings as `PerformanceLimit`. Keep frame writes cancelable rather than making them synchronous, because a synchronous write to a hung FFmpeg cannot be canceled. The half-second stall limit is unchanged.
