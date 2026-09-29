# Architecture

## Projects

- `SimpleCapGIF.App`: WPF windows, state presentation, user input, and service orchestration
- `SimpleCapGIF.Core`: pixel geometry, output sizing, toolbar placement, state transitions, settings, and size estimation
- `SimpleCapGIF.Windows`: DXGI/D3D11, Win32, cursor composition, FFmpeg processes, and atomic output storage
- `SimpleCapGIF.Localization`: Windows UI-culture resolution and shared English/localized resources
- `SimpleCapGIF.Core.Tests`: platform-independent unit tests and localization contract tests
- `SimpleCapGIF.IntegrationTests`: synthetic FFV1-to-GIF/WebP encoding, failure paths, and capture lifetime tests

Dependencies point from App and Windows toward Core and Localization. Localization targets plain `net10.0`, so Core remains platform-independent while every layer can produce consistent user-facing messages.

## Capture flow

```text
Selecting
  → physical-pixel CaptureRequest
  → wait for the WPF/DWM transition to settle
  → DXGI Output Duplication
  → D3D11 video processor crop/scale/rotation
  → output-sized staging texture readback
  → bounded BGRA frame buffer + cursor composition
  → FFmpeg stdin (FFV1 Matroska)
  → stop
  → GIF palette pipeline or libwebp animation
  → partial verification
  → atomic final rename
```

Application-owned capture and sample buffers are bounded. One frame buffer remains owned until its FFmpeg stdin write completes. Two consecutive writes of at least 500 ms stop capture safely, and FFmpeg stdout/stderr are drained concurrently. External FFmpeg filter memory is separate: the 30-second high-change GIF experiment peaked at 4.62 GB sampled private memory and took 567.21 seconds. App queue bounds do not cap that memory or guarantee fast encoding.

The app waits for the recording-state windows to reach DWM composition before creating Desktop Duplication. It then retains the newest frame during a short initial settling interval. This prevents a transient excluded-window frame from becoming the permanent frame of a static recording.

## HDR capture and tone mapping

HDR displays are captured through a linear FP16 path and tone-mapped to SDR for GIF and WebP output. HDR metadata and dynamic range are not preserved in the saved file.

An output is treated as HDR when `IDXGIOutput6` reports more than 8 bits per color and a PQ/BT.2020 color space. For those outputs, Desktop Duplication requests `R16G16B16A16_Float` first and `B8G8R8A8_UNorm` as a fallback. SDR outputs continue to use the original BGRA8 duplication path and do not pass through the HDR shader.

The D3D11 video processor performs crop, resize, and rotation into a linear `R16G16B16A16_Float` texture. A full-screen pixel shader then:

1. Normalizes linear RGB by `1000 / SDRWhiteLevel` from `DISPLAYCONFIG_SDR_WHITE_LEVEL`, then computes Rec. 709 luminance. The value is queried for the captured DXGI device through its active CCD source/target path when the HDR processor is initialized. This removes the Windows SDR-content brightness multiplier before tone mapping.
2. Leaves luminance at or below the `0.75` knee unchanged.
3. Compresses brighter values into the remaining SDR range with an exponential shoulder.
4. Scales RGB by the luminance ratio, clamps it to `[0, 1]`, and applies the standard linear-to-sRGB transfer function.
5. Writes BGRA8 pixels for cursor composition and the existing FFmpeg encoding pipeline.

The white-level query retries a topology buffer resize at most three times. Unavailable/zero values or conflicting mirrored targets retain the 80-nit reference and emit a Trace message. The level is sampled once per capture session; changing SDR brightness during recording requires a new recording. See [Microsoft SDR white-level units](https://learn.microsoft.com/en-us/windows/win32/api/wingdi/ns-wingdi-displayconfig_sdr_white_level).

This is display-referred conversion for natural-looking SDR animation, not an HDR export pipeline. The fixed curve does not read per-title mastering metadata, preserve values above SDR white, or embed HDR metadata in GIF or WebP.

`HdrToneMappingTests` covers format selection, curve behavior, shader compilation, and shader execution on the D3D11 WARP device. Manual release testing still requires an HDR monitor to check real Desktop Duplication input, highlight detail, color appearance, rotation, cropping, and scaling.

## Coordinates and DPI

Capture now runs on one synchronous dedicated worker that owns DXGI/D3D creation, calls and disposal. Immediate readback remains: measured Map cost did not justify a staging ring. A monotonic output time grid holds the last frame across short missed slots, limits catch-up to half a second and excludes acquisitions after stop. GIF final delay respects the stop boundary. Buffer budgets and failure policies are detailed in [decisions.md](decisions.md).

System interruption may finalize and verify a partial FFV1 recording; explicit cancellation discards the current session. A failed save retains only the current session's retry/change-folder/discard actions. Active leases prevent cleanup of live recordings; inactive recoverable sessions expire after 24 hours with a three-session/16 GiB cap. This does not implement automatic restoration or a recovery history.

Saving progress is stage-based and guarded by recording generation plus encode-attempt identity. Cancel, retry, close and state transitions invalidate old callbacks. The minimal runtime manifest is embedded in the Windows assembly; application lookup uses only bundled resources. Test fixtures and reference comparisons use separate pinned full tools, never an automatic runtime fallback.

The v0.3.1 region placement record stores a monitor device-interface identity, previous physical bounds, and relative region coordinates. `RegionRestoreService` performs restoration without Win32 or WPF dependencies. A unique identity match preserves relative pixels; resolution changes map the normalized center. Missing or ambiguous identities use the cursor monitor (primary if cursor lookup fails) and center the prior size. Invalid placement data resets independently from recording preferences. Startup always uses region mode; full screen does not overwrite the saved custom region.

Confirmed region edits are debounced for 150 ms. `JsonSettingsStore` freezes each request into bytes and queues writes by full path, including requests from different store instances. Unique process/GUID temporary names prevent temporary-file collisions; across processes the last successful atomic replacement wins. Only the owning request deletes its temporary file. Normal shutdown cancels debounce, awaits resource cleanup, and flushes a final snapshot. Cleanup and persistence failures are reported independently through Trace.

Completed offers Record in the same action slot and preserves the five-second status display. Starting from Completed goes directly to Countdown or Recording. A command gate and session generation checks prevent old queued stop/cancel operations, sample callbacks, completion timers and deferred layout callbacks from changing a newer session.

The most recent successful path and size stay in memory until exit. Encoding/verification and final rename finish before Completed is published. Clipboard and settings work then run independently, without holding the recording command gate. Failures use an inline toolbar notice and never discard the successful output. Clipboard retries are limited to three attempts, 80 ms apart. Each native attempt acquires the clipboard lock before checking its original sequence number; a changed sequence aborts before emptying or replacing the clipboard. File copying retains CF_HDROP semantics; path copying uses Unicode text. Local copy shortcuts require Selecting/Completed and non-editing app focus.

F12 remains readable in legacy JSON but cannot be registered or selected. Startup attempts Ctrl+Shift+R for that legacy value; the UI reflects the actual registration, including Disabled on startup failure. Cancel uses Ctrl+Shift+F11 with checked registration. Changing a hotkey registers the replacement before releasing the old binding. Persistence failure keeps the valid runtime binding and reports an inline notice rather than pretending that a rollback succeeded.

Core `PixelPoint`, `PixelSize`, and `PixelRect` values use integer physical pixels only. WPF DIP conversion happens at the window boundary using per-monitor DPI. Once a region fits entirely inside another monitor, the app switches its active HWND and DPI using physical cursor coordinates. Rotated monitors map coordinates into the unrotated duplication surface before GPU rotation.

`PresetRegionService` creates exact physical-pixel preset regions while preserving the center and clamping to monitor bounds. Oversized presets are rejected. `Original` preserves the region and only rounds output dimensions down when an encoder-compatible even size is required.

The selection border and toolbar are independent top-level HWNDs. Both must accept `WDA_EXCLUDEFROMCAPTURE` before recording can start.

The toolbar retains the physical top-left origin calculated in Selecting through Recording, Encoding, and Completed. Record and Stop share a fixed action slot. The localized two-row selecting layout stretches its second row to the overall toolbar width, keeping Exit aligned with the final dropdown even when translated first-row labels are longer.

## Localization

English is embedded as the neutral `en-US` resource. Eight localized satellite assemblies provide Korean, Japanese, Simplified and Traditional Chinese, Brazilian Portuguese, neutral Spanish, German, and French. `UiCultureResolver` maps Windows regional variants to these supported cultures before any WPF window is created; unsupported cultures use English. Regional number and date formatting remains independent from the UI language.

## Size estimate

Until the first sample, the estimator uses conservative format/pixel/FPS baselines. It then encodes up to the last two seconds at a maximum long edge of 320 px and 6 FPS. A separate first-frame encode splits fixed container/frame cost from variable frame-change cost, preventing static recordings from multiplying the initial cost by elapsed time.

Resolution and FPS scaling are nonlinear. Samples run at most once every two seconds with one low-priority FFmpeg thread. An EWMA smooths samples, and successful output updates a per-format/preset calibration ratio toward `actual / estimated`. Short recordings that finish before a sample do not train the conservative baseline.

## File integrity

FFmpeg executable SHA-256 values are verified before use. GIF output is checked with ffprobe for container, frame count, duration, and `NETSCAPE2.0`/`ANIMEXTS1.0` infinite-loop metadata. Animated WebP is verified directly through RIFF `ANIM/ANMF` chunks.

If libwebp optimizes an unchanged recording into one still image, SimpleCapGIF reuses the compressed frame to build an explicit animation timeline without changing pixels. Coalesced identical frames are valid when the output frame count is positive and no greater than the capture count, and total duration remains within one capture-frame interval.
