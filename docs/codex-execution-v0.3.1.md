# v0.3.1 implementation and verification record

## Result — 2026-09-30 (Asia/Seoul)

G031-00 through G031-06 were implemented in order, followed by a final regression audit. Automated checks and packaging completed. Interactive/hardware checks that could not be performed are explicitly **미실행** below; this is not a claim that every manual release gate passed.

- Baseline / current HEAD: `7dd2d90c121c716c0691a0f0f955f072e2b37d5d`, branch `main`.
- Completion commit: **미생성**; changes remain in the working tree. The starting working tree was clean.
- Environment: Windows 11 Pro x64 `10.0.26200` (build 26200), PowerShell `7.6.6`.
- Initially installed SDK: `10.0.301`; repository requires `10.0.302`. The pin was not changed.
- Final required commands used SDK `10.0.302`, extracted only to ignored `artifacts/sdk-10.0.302`. The command process PATH and DOTNET_ROOT selected that SDK; no machine-wide SDK installation was performed.
- SDK archive was downloaded from the URL and SHA-512 published in Microsoft's [10.0 release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json). Verified SHA-512: `7d170ed75fa9af34c00646621d92011dbd71943952e2787cd15df9be78e6452b55dadef34d7eff77b802e6af4959e071a55855ac649afeac70901c3a2a258716`.
- No tag, commit, push, GitHub Release publication, or deployment-permission change was performed.

## G031-00 — baseline and boundaries

- Added nine 0.3.0 JSON fixtures: defaults, plus GIF/WebP crossed with AltF9, ControlShiftR, F12 and Disabled. `LegacySettingsTests` verifies format, FPS, preset, folder, recording options, size and calibration.
- Extracted pure command resolution into `RecordingCommandResolver`, retaining the App adapter. Extracted physical-pixel centering/restoration into `RegionRestoreService`.
- Recorded the original five-second completion display and fixed Record/Stop action-slot contract. Completed previously resolved to None; G031-03 intentionally changes it to Start.
- Existing Core baseline: **82 passed**. The first full baseline attempt overlapped boundary extraction and failed with CS0104 against a stale App assembly; it is not counted as a clean integration baseline. A complete rebuild after extraction passed Core **97** / integration **76**.

## G031-01 — saved region and restoration

- Added schema version and one placement record, preserving `LastCustomRegionSize`. Raw integer fields allow damaged placement to be rejected independently of unrelated preferences.
- Identity uses the OS monitor device-interface name returned by `EnumDisplayDevicesW` with `EDD_GET_DEVICE_INTERFACE_NAME`; neither HMONITOR, enumeration order nor friendly name is persisted. Missing or multiple active identities fall back. [Microsoft API contract](https://learn.microsoft.com/ko-kr/windows/win32/api/winuser/nf-winuser-enumdisplaydevicesw).
- Exact relative physical pixels survive monitor movement; resolution/rotation changes map the normalized center and clamp the preserved size. Missing/ambiguous monitors use cursor/primary fallback and center the previous size. DPI does not enter Core pixel calculations.
- Startup chooses the restored monitor before positioning the WPF border. Existing toolbar placement recalculates from that region. Startup stays in custom-region mode; full screen saves the remembered custom region/preset.
- Tests cover exact restoration, negative coordinates, monitor repositioning, rotation/resolution, missing/ambiguous identity, missing fields, malformed/overflow numbers, too-small geometry, invalid legacy size, schema fallback and JSON round-trip. Explicit null legacy size also preserves the save folder.
- Stage verification: Core **109** / integration **76** passed; later audit cases are included in the final **128** Core tests.

## G031-02 — ordered persistence and shutdown

- All Thumb drag completions and accepted presets request a 150 ms debounced save; dragging does not write each frame.
- Each request freezes its settings into bytes. One process-wide queue per full path orders writes across store instances. A failed request does not poison subsequent requests.
- Temporary names include process ID and GUID. Only the current writer's temporary file is cleaned. Cross-process policy is **last successful atomic replacement wins**, without merging or IPC; a failed replacement keeps the previous file.
- Closing has a reentry guard, disables further window input, cancels debounce and waits asynchronously for command cleanup, then saves the final snapshot. Cleanup and persistence failures are traced independently without adding a modal dialog.
- `SettingsWriteTests` submits 100 requests across store instances, mutates caller-owned dictionaries after submission, and awaits only the final request to prove it flushes preceding requests. Locked-file tests verify exact previous bytes, foreign-temp preservation and recovery.
- Stage verification: Core **111** / integration **76** passed. Normal desktop close/relaunch and a two-process stress run remain **미실행**.

## G031-03 — immediate restart and session isolation

- Completed resolves to Start and accepts immediate/countdown restart. The localized Record action occupies the existing action slot; file opening is a separate status/menu action.
- Start uses a nonqueued command gate; stop/cancel use the gate and generation rechecks. Completed is published after session resources and the gate are released. Start delay and the five-second display are retained.
- Session generations guard queued sample callbacks, completion timers, automatic-stop callbacks and deferred Selecting layout. Capture-failure cleanup also acquires the gate.
- Tests cover 20 state-machine cycles with/without countdown, invalid duplicate transitions, 20 stale completion timers, cancellation at the delay boundary, hotkey routing, and nine-language action-slot layout. The layout audit uses a real translated retry message and verifies Completed does not require a wider toolbar than Selecting.
- The 20-cycle state test and timer tests do not simulate 20 real DXGI recordings; that hardware/input acceptance check remains **미실행**.

## G031-04 — independent completion outcomes and recent result

- Successful encoding/verification/final rename establishes the saved path and byte count before side effects. Clipboard and settings work execute independently after Completed and do not hold the recording gate. Their failures keep the successful file and use inline notices.
- The latest successful result stays in memory across failed/canceled attempts and the five-second timeout. Settings and completion context menus offer open, copy file, and copy path. Missing files have a distinct nonmodal notice.
- Ctrl+C / Ctrl+Shift+C operate only with app focus in Selecting/Completed and do not intercept editing controls. No global copy hotkey is registered.
- Clipboard retry is bounded to three attempts with 80 ms asynchronous waits. The native clipboard lock encloses the original-sequence comparison and replacement, preventing a retry from overwriting newer contents. File copies retain CF_HDROP semantics; path copies use Unicode text. [Microsoft clipboard guidance](https://learn.microsoft.com/en-us/windows/win32/dataxchg/using-the-clipboard).
- Tests cover busy/retry exhaustion, success on the final attempt, changed contents, superseded requests, deleted-file results, sequence checks under the lock, lock release on failure, CF_HDROP payloads and local shortcut gating. They do not overwrite the user's real clipboard.
- Existing settings-failure tests plus the new ordered-write failure tests verify failure handling. Inspection of the successful completion path confirms that neither clipboard nor settings failure calls MessageBox or deletes output.
- Stage verification: Core **121** / integration **84** passed, before final lock/schema cases.

## G031-05 — global hotkeys

- F12 remains readable in legacy JSON but is neither selectable nor registered. Startup attempts Ctrl+Shift+R for legacy F12, reports migration, and reflects Disabled if registration fails. Existing valid Alt+F9, Ctrl+Shift+R and Disabled choices are preserved.
- Cancel uses Ctrl+Shift+F11 and checks registration success. Neither alternative is documented as conflict-free. F12 is [reserved by Microsoft](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey).
- Replacement registers the new binding before releasing the old one. Registration failure preserves the old runtime state. Persistence failure keeps the successful runtime choice and reports an inline notice instead of claiming an unchecked rollback.
- Injectable Win32 registration calls test migration success/conflict, no F12 call, preservation of existing choices, replacement ordering, failure state and cancel registration. Real competition with a game/other app remains **미실행**.
- Updated nine resource sets, cancellation menus, user READMEs and manual checklist. Resource parity checks cover **104** keys and placeholders.
- Stage verification: Core **121** / integration **91** passed.

## G031-06 — package, documentation and final checks

- Product version `0.3.1`; assembly/file version `0.3.1.0`.
- Build workflow selects the SDK from `global.json`, derives artifact name/path from the package script's returned ZIP, verifies that path exists, and uses `if-no-files-found: error`. The GitHub-hosted workflow itself was not dispatched.
- English/Korean README, development guide, architecture, decisions and manual checklist updated. Developer Goal documents remain outside the portable ZIP allowlist.
- Both README images were regenerated from actual WPF and visually inspected; they are byte-identical to the existing selecting-screen images, so no image changes are needed.
- The renderer gained optional state/scale arguments. Completed/retry/settings-failure previews were rendered and inspected in all nine languages at 1x and 2x. No clipped buttons/text were observed. These are off-screen renders, not physical-monitor DPI tests.
- Final diff inspection confirms no changes to DXGI capture, FFV1/encoding code, FFmpeg version/hash/quality settings, `.gitattributes`, or `.editorconfig`. The warning threshold remains 30,000,000 bytes.

### Required command results

Commands ran in `D:\SimpleCapGIF` with the locally verified SDK 10.0.302 selected in the command process environment. Full logs are in `artifacts/verification/v0.3.1` (ignored local artifacts).

| Command | Result | Evidence |
|---|---|---|
| `./scripts/verify-text-format.ps1` | PASS; UTF-8 without BOM, CRLF | `text-format-final.log` |
| `dotnet restore SimpleCapGIF.sln` | PASS | `restore.log` |
| `dotnet build SimpleCapGIF.sln -c Release --no-restore` | PASS; 0 warnings, 0 errors | `build-final.log` |
| `dotnet test SimpleCapGIF.sln -c Release --no-build --filter "Category!=Soak"` | PASS; Core 128, integration 94; 0 failed/skipped | `test-final.log` |
| `dotnet test tests/SimpleCapGIF.IntegrationTests/SimpleCapGIF.IntegrationTests.csproj -c Release --no-build --filter "Category=Soak"` | PASS; 1 test, 60-second synthetic capture/real FFmpeg lifetime run | `soak-final.log` |
| `./scripts/package.ps1` | PASS; self-contained ZIP and executable version contracts | `package-final.log`, `package-audit.json` |
| `git diff --check` | PASS | Final worktree audit |

Early failures were not counted as passes: missing SDK 10.0.302; sandbox NU1301 network denial; the mixed-build CS0104 baseline attempt; a locked-file test expecting IOException instead of the observed UnauthorizedAccessException; CA2016 for deliberately uncanceled failure cleanup; CA1861 in test array assertions; and CS9007 in a new raw-string JSON fixture. All were addressed and the final required commands passed. The SDK pin and failure filters were not relaxed. Early supplemental 10.0.301 runs are historical evidence only.

### Final package

- Path: `artifacts/package/SimpleCapGIF-v0.3.1-win-x64.zip`
- Product/file version: `0.3.1` / `0.3.1.0`
- ZIP size: `164721253` bytes
- SHA-256: `947FC0C59943511383A8E3051E4822A2F54AB4EF8487BA7B989D423395AB14F0`
- Independently checked exact allowlist: **11 files**; root executable, three FFmpeg/license files, four user/legal documents, three README images. No developer docs or loose assemblies.
- Extracted and inspected versions in `artifacts/verification/v0.3.1/extracted-final-1982fb1eccc544f28a1475c68068a917`.
- Launching that extracted GUI and recording with fresh/existing user settings: **미실행**. Extraction and metadata inspection are not a launch test.

## Required regression matrix and unexecuted checks

The available tools do not provide native desktop interaction for this task. No game, mixed-DPI/rotated monitor or physical HDR/SDR capture setup was exercised. Existing user settings and clipboard contents were not replaced to manufacture a manual pass.

| Scenario | Automated/static evidence | Manual result |
|---|---|---|
| 0.3.0 settings → 0.3.1 | 9 fixtures, field preservation, schema/missing/invalid geometry tests | Interactive migration: **미실행** |
| Move region, close without recording, restart | Drag-completion wiring; final snapshot queue flush; placement round-trip | Desktop close/relaunch: **미실행** |
| Negative coordinates, mixed DPI, rotation | Pure physical geometry tests; unchanged DIP conversion; WPF renders | Real monitors/capture pixel matching: **미실행** |
| Monitor removed/rearranged/resized | Identity ambiguity, relative position, normalized center and clamp tests | Physical hot-plug/reconfiguration: **미실행** |
| Full-screen toggle | Saves remembered custom region/preset; no persisted full-screen flag | Interactive toggling/relaunch: **미실행** |
| Completed restart / repeated input | 20-cycle state test, stale-timer tests, generation guards, action-slot layout | 20 real button/hotkey recordings: **미실행** |
| Clipboard/settings failures | Bounded retry, locked-sequence logic, JSON replacement failures, payload/shortcut tests; no completion modal path | Actual clipboard contention and game focus: **미실행** |
| Automatic/manual stop race | Gate/state/generation guards and automatic-stop cancellation tests | Real race / output-count observation: **미실행** |
| 8-second default GIF/WebP fixtures | Existing synthetic encoding, size, duration, loop and timeline tests passed | Viewer playback: **미실행** |
| HDR/SDR, cursor, UI exclusion | Existing WARP shader and overlay tests passed; engine unchanged | Real display visual regression: **미실행** |
| Long translations, 100%/200% | 9-culture layout tests; 18 WPF renders visually inspected at 1x/2x | Actual monitor scaling: **미실행** |
| Extracted ZIP, fresh/existing setup | Exact allowlist, extraction, executable version metadata | Interactive launch/capture: **미실행** |

## Remaining risk and v1.0.0 handoff

- No known failing automated test remains. Manual acceptance and game-focus/hardware behavior are unverified as listed above; do not describe this as a fully manually validated release.
- Cross-process settings writes intentionally use last successful atomic replacement, without a merge. A two-process stress run is **미실행**.
- Monitor connection changes may alter the device-interface identity; fallback is deliberate and keeps a visible region. Real monitor hardware coverage remains a release-check task.
- Clipboard file paste behavior depends on the receiving app. No image conversion or paste compatibility guarantee was added.
- No window snap, automatic FPS/resolution, 60 FPS, editor, MP4/audio, tray/IPC, or recent-file library was added. The separate v1.0.0 plan remains unchanged.
- Tag / GitHub Release: **미수행**.

## Post-commit HDR desktop brightness correction — 2026-09-30

- After `334fb1d`, the user reported excessive brightness when recording ordinary desktop content with Windows HDR enabled. The existing shader did not remove Windows' SDR-white multiplier.
- HDR initialization now resolves the captured DXGI device name to its active CCD source/target and reads `DISPLAYCONFIG_SDR_WHITE_LEVEL`. Linear FP16 RGB is multiplied by `1000 / SDRWhiteLevel` before the existing curve. SDR BGRA8 capture is unchanged. The value is sampled per session; unavailable/zero values and conflicting mirrored targets use the previous 80-nit reference with a Trace diagnostic.
- A read-only local probe returned `DISPLAY1: HDR=True, scale=0.2, referenceNits=400` and `DISPLAY2: HDR=False, scale=1, referenceNits=80`. This confirms the current HDR desktop uses five times the reference white. No display settings were changed and no screen content was captured by the probe.
- SDK 10.0.302 Release build: PASS, zero warnings/errors. Non-Soak solution tests: PASS, Core 128 and integration 102, zero failures/skips. Added CPU invariance and actual WARP shader checks for 80/160/240/480-nit SDR whites, plus zero-value fallback and CCD path size checks.
- The optional probe's first restore failed with NU1900 because sandbox networking prevented NuGet audit access. A network-permitted retry succeeded without changing audit settings or suppressing warnings.
- User manual validation: after testing the corrected Release build on the current HDR desktop, the user accepted the brightness/color improvement. No controlled reference comparison was recorded. Mixed-monitor visual checks and HDR games remain **미실행**. Existing highlight compression remains unchanged and game-specific mastering is not handled.
- The user subsequently authorized committing this correction and publishing v0.3.1. The package hash recorded above is historical and predates this correction and the selection-border change; the release workflow will build the tagged source into a new asset.

- Release preparation: the 60-second Soak test was rerun after the HDR correction and passed (1 test, zero failures/skips).
