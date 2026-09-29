# Developing SimpleCapGIF

This document is the entry point for building, testing, packaging, and contributing to SimpleCapGIF.

## Requirements

- Windows 10 or 11 x64
- .NET 10 SDK
- PowerShell 7 for validation/package smoke; build hooks also support Windows PowerShell 5.1
- Internet access for NuGet and the first reference fixture-tool fetch

## Build and test

```powershell
./scripts/verify-text-format.ps1
dotnet restore SimpleCapGIF.sln
dotnet build SimpleCapGIF.sln -c Release --no-restore
dotnet test SimpleCapGIF.sln -c Release --no-build --filter "Category!=Soak"
```

The app build restores the checked-in minimal dependency ZIP, verifies the manifest's archive/file hashes and required codecs, and copies runtime files into `resources/ffmpeg`. Full reference tools used to create test inputs are separate from application runtime tools.

The integration suite uses the pinned FFmpeg binaries and includes synthetic GIF/WebP encoding and failure cleanup. The 60-second capture-lifetime soak test runs in the weekly `soak` workflow or manually with:

```powershell
dotnet test tests/SimpleCapGIF.IntegrationTests/SimpleCapGIF.IntegrationTests.csproj -c Release --filter "Category=Soak"
```

## Package

```powershell
./scripts/package.ps1
```

The filename follows `Directory.Build.props`: currently `artifacts/package/SimpleCapGIF-v1.0.0-rc.1-win-x64.zip`. This is an unpublished candidate. Its root contains the self-contained single-file `SimpleCapGIF.exe` and `resources`. Pinned FFmpeg binaries are under `resources/ffmpeg`; English/Korean user READMEs, images and legal notices are under `resources/docs`. Matching dependency sources, notices and rebuild inputs are also bundled. General developer documentation stays repository-only. Use a fresh `-OutputRoot` to preserve previous package evidence.

## Repository map

- `SimpleCapGIF.App`: WPF windows, user input, and orchestration
- `SimpleCapGIF.Core`: platform-independent geometry, settings, state, placement, and size estimation
- `SimpleCapGIF.Windows`: DXGI/D3D11 capture, Win32 integration, FFmpeg, and session storage
- `SimpleCapGIF.Localization`: culture resolution and shared `.resx` resources
- `tests`: platform-independent and Windows integration tests
- `tools/SimpleCapGIF.ReadmeRenderer`: off-screen rendering of the real WPF toolbar for the user READMEs
- `docs`: architecture, decisions, and manual release checks

See [architecture.md](docs/architecture.md), [decisions.md](docs/decisions.md), and the [manual test checklist](docs/manual-test-checklist.md).

The v0.3.1 implementation and command results are recorded in [the execution record](docs/codex-execution-v0.3.1.md). Respect `global.json` when running release gates. Supplemental runs on a different SDK must be labeled separately. Build CI derives its artifact name/path from the package script's returned ZIP and fails if that file is absent.

## FFmpeg integrity

`FfmpegToolchain` embeds `dependencies/ffmpeg-minimal.json`, which pins runtime version, binary hashes and the dependency artifact. `scripts/fetch-ffmpeg.ps1 -Minimal` restores that archive; `scripts/verify-ffmpeg.ps1 -Minimal` checks tools and licensing flags. Default application resolution accepts only its bundled `resources/ffmpeg`. The internal reference comparison path has a separate immutable manifest and is never an application fallback. Do not replace binaries or update hashes without recording the decision and rerunning the encoding suite.

## Localization

English (`Resources/Strings.resx`) is the canonical and fallback language. Supported localized resources are `ko-KR`, `ja-JP`, `zh-Hans`, `zh-Hant`, `pt-BR`, neutral `es`, `de-DE`, and `fr-FR`.

When adding or changing a string:

1. Add the key to the English resource and every localized resource.
2. Preserve composite-format placeholders such as `{0}` and `{1}` exactly.
3. Keep technical tokens such as GIF, WebP, FPS, MB, FFmpeg, dimensions, and file names unchanged unless the unit has an established localized form.
4. Route visible XAML text, tooltips, automation names, progress text, errors, and exceptions through `AppStrings`.
5. Run resource parity tests and inspect long German, French, and Spanish layouts at 100% and 200% DPI.

The app chooses a supported UI culture from the Windows UI culture at startup. Unsupported languages use English. There is no in-app language setting and no live language switch.

## README images

The logo in `images/simplecapgif-logo.png` is copied from the application icon. Regenerate the English toolbar preview after visible toolbar changes:

```powershell
dotnet run --project tools/SimpleCapGIF.ReadmeRenderer/SimpleCapGIF.ReadmeRenderer.csproj -c Release -- en-US images/simplecapgif-app.png
dotnet run --project tools/SimpleCapGIF.ReadmeRenderer/SimpleCapGIF.ReadmeRenderer.csproj -c Release -- ko-KR images/simplecapgif-app.ko-KR.png
```

The renderer loads `ToolbarWindow.xaml` and its localized bindings directly, so the preview stays aligned with the shipped controls rather than a separately drawn mockup. Inspect the PNG before packaging; `scripts/package.ps1` verifies that both README images are present in the portable ZIP.

For completion/notice layout checks, the renderer also accepts an optional state and scale (1 or 2), for example `de-DE artifacts/completed-de.png Completed 2`. This is an off-screen WPF rendering check, not a substitute for testing actual monitor DPI, capture exclusion, or game focus.

## Release verification

Run `./scripts/validate.ps1 -OutputRoot artifacts/validation-<new-name>` from a clean checkout. The shared local/CI path runs build, non-Soak tests, Soak, packaging and the extracted application smoke. `verified-artifact` contains the exact tested ZIP, smoke report and `validation.json` with commit, dirty state and ZIP/runtime-manifest hashes. Working-tree candidates are explicitly marked dirty.

Complete the manual checklist against that exact commit and ZIP hash. The release workflow is manual, requires explicit publication approval and an existing matching tag, and publishes the same validated artifact after checking hashes and commit identity. It does not rebuild at publication. RC packages use prerelease and never stable latest. Neither hosted CI nor publication has been executed for this candidate; local automatic checks do not establish hardware compatibility.

## Opt-in performance diagnostics

Set `SIMPLECAPGIF_DIAGNOSTICS_ROOT` to a writable local directory before launching a development build. Each capture/encode operation writes one JSON summary on disposal; no frame content is logged or sent externally. CPU wall-time histograms separate acquisition, GPU command submission, Map waits, copies, cursor, estimation, pipe writes, finalization, encoding and verification. GPU submission timings are not hardware GPU execution times.

The collector holds 32 histogram bins per fixed stage and at most 32 process records per operation. Process memory is sampled every 100 ms; short-lived peaks may be missed and unavailable samples stay null. Omitted process records are counted. The diagnostic file is written after the operation, and an unwritable destination must not fail recording. File retention is managed by the developer, not a per-frame event queue.

With diagnostics enabled, `SIMPLECAPGIF_DIAGNOSTICS_NO_CURSOR=1` and `SIMPLECAPGIF_DIAGNOSTICS_NO_SAMPLES=1` disable the respective work for experiments. They do not alter saved user preferences. Remove all three variables for normal runs. End-to-end encoding overhead and limitations are recorded in [performance-baseline.md](docs/performance-baseline.md); compare A and B with identical instrumentation.

The benchmark tool also supports real DXGI capture of its own visible moving WPF window:

```powershell
dotnet run --project tools/SimpleCapGIF.Benchmarks/SimpleCapGIF.Benchmarks.csproj -c Release -- --desktop <runtime-root> <new-output-directory> 800 450 15 8 '\\.\DISPLAY1'
```

Choose the explicit monitor device name for repeatability. The tool performs a warmup and three measured recordings and writes a fixture PNG and timing JSON. Verify decoded capture pixels against the fixture before accepting timings: a valid file can still contain the wrong region. The tool uses physical HWND bounds and per-monitor-v2 awareness. Run sequentially with other benchmarks stopped; this is an animated desktop fixture, not a game benchmark.

## Minimal runtime package verification (v1.0.0 work in progress)

App builds embed `dependencies/ffmpeg-minimal.json` and copy the pinned minimal tools into `resources/ffmpeg`. Default runtime lookup no longer searches CWD, PATH, `SIMPLECAPGIF_FFMPEG_ROOT` or repository caches. The integration suite alone copies the full reference encoder into `fixture-tools` for input generation and independent pixel decoding; conversion/estimation/verification use the minimal runtime.

Use `scripts/fetch-ffmpeg.ps1 -Minimal` / `scripts/verify-ffmpeg.ps1 -Minimal` to inspect the candidate. The legacy default of fetch/verify is retained for fixed fixture tooling during migration. Build targets and package.ps1 explicitly select minimal. Source rebuild instructions are in docs/ffmpeg-minimal-build.md; ordinary builds reuse the checked-in dependency ZIP.

`package.ps1 -OutputRoot <fresh-directory>` refuses to overwrite earlier evidence. Package validation uses the actual self-contained executable, not a separately compiled test runner:

```powershell
./scripts/package.ps1 -OutputRoot artifacts/package-candidate
./scripts/test-package-runtime.ps1 -ArchivePath artifacts/package-candidate/SimpleCapGIF-v1.0.0-rc.1-win-x64.zip -OutputDirectory (Join-Path $env:TEMP ('SimpleCapGIF-smoke-' + [Guid]::NewGuid().ToString('N')))
```

The example filename reflects the current intermediate version, not a released v1.0.0. `test-package-runtime.ps1` requires PowerShell 7, a fresh directory outside the repository, and preserves evidence. It removes FFmpeg overrides from the successful child and uses a restricted PATH, then supplies valid decoys during failure cases to test that fallback does not occur. Tests cover synthetic FFV1/GIF/WebP verification plus missing/modified runtime components. The `--runtime-smoke <fresh-output-directory>` diagnostic entry point does not create a window, record the screen or access user settings. It is not a replacement for clean-Windows, GUI, HDR or game testing.

Synthetic lifetime/resource qualification (fresh output directory):

```powershell
dotnet run --project tools/SimpleCapGIF.Benchmarks/SimpleCapGIF.Benchmarks.csproj -c Release -- --stress artifacts/verification/stress-run
```

This records twenty one-second 800x450/15 FPS sessions alternating GIF/WebP, followed by a thirty-second 1280x720/30 FPS synthetic moving-color session encoded to both formats. It uses the production capture scheduler/pipe, estimator, encoders, verifiers, leases and cleanup with a synthetic frame source. Per-session reports retain frame/duration/output sizes, temporary file bytes and post-disposal app private/RSS/managed bytes and handle count. Diagnostics sample app/child CPU/private/RSS/handles every 100 ms; short peaks may be missed. A surviving runtime process or unremoved session folder fails the run. Output animations and diagnostic reports are retained outside the deleted session directories. This is not a DXGI, HDR or game performance measurement, and does not force garbage collection to manufacture a lower memory observation.

For a focused repeat of only the high-load profile use `--stress-high <fresh-output-directory>`. The diagnostic watchdog is fifteen minutes; a timeout remains a failed measurement, not proof that the app must reject slow encodes. Session metadata is saved before encoding and exception details are retained. High-load order is WebP then GIF. Earlier `stress-02` evidence used the five-minute limit and timed out during GIF; preserve it when comparing later runs.
