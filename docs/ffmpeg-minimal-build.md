# Minimal FFmpeg build

Status: the app uses the pinned minimal candidate; the full tool is confined to test fixtures and explicit reference comparisons. Core 136/integration 132, 60-second Soak, repeated/high-load encoding and the extracted RC application checks passed. Hardware qualification and clean-commit final packaging remain open. No tag or release is published.

## Pinned inputs

`dependencies/ffmpeg-minimal.json` owns the source commits/archive hashes, Ubuntu tool package URLs/hashes, compiler configuration, source version and deterministic timestamp input. `outputs` pins the reviewed build-06 candidate after CLI and production file qualification. The input snapshot inside the ZIP still has `outputs: null`. Do not generate runtime allowlisted hashes from whatever executable happens to be on disk.

- FFmpeg: `8c9502e9b048e21e1cae96477e338ac0635645ba`, the exact source commit named by the v0.3.1 binary.
- libwebp: `733c91e461c18cf1127c9ed0a80dccbcfed599d3`, taken from BtbN build recipe `8c736b2d6fe5da2a10a8896d01e53bfb0ca4f665`, the latest recipe commit before the original binary's 2026-07-26 date. The original binary does not independently expose its libwebp source commit; this is recipe-based provenance, not a binary proof.
- Cross compiler: Ubuntu MinGW GCC `13.2.0-6ubuntu1+26.1`, POSIX thread variant. The original binary used GCC 15.2.0/crosstool-NG. Record this toolchain difference in every B→C comparison; do not attribute all differences solely to removing unused components.
- Host: Ubuntu 24.04 x86-64, Python 3.12, GNU make, pkg-config and ordinary Ubuntu host C runtime/support libraries. The script extracts pinned tool packages below the workspace without installing packages system-wide. This is a repeatable build procedure, not a hermetic or bit-identical-build claim.

## Build

On Ubuntu 24.04, or in its WSL distribution from the repository directory:

```text
python3 scripts/build-minimal-ffmpeg.py --jobs 4
```

On Windows with the current workspace:

```powershell
wsl -d Ubuntu -- sh -lc 'cd /mnt/d/SimpleCapGIF && python3 scripts/build-minimal-ffmpeg.py --jobs 4'
```

The script downloads verified source/tool archives, builds static libwebp and then FFmpeg/ffprobe, and writes `artifacts/minimal-ffmpeg/output/build-report.json` with the exact input-manifest hash, compiler identity and candidate hashes/sizes. It does not modify application runtime hashes or publish artifacts. A source stamp rejects a changed source archive identity in an existing build directory. Use a clean checkout/workspace to reproduce from pristine source, rather than treating a manually edited cached source directory as a reproducibility result.

The source-version override prevents FFmpeg's version script from accidentally describing the enclosing application's Git repository. Runtime CPU dispatch remains enabled; baseline x86-64 with generic tuning is selected, and no `-march=native` is used. SIMD-specific libwebp objects retain upstream runtime dispatch.

## Qualification before switching runtime

- Inspect actual `-version`, configure flags, encoder/decoder/filter/muxer lists and PE imported DLLs. Reject GPL/nonfree/x264/x265 and unintended external DLL requirements.
- Use the fixed full v0.3.1 toolchain only for fixture generation/independent decoding. Run the candidate on raw BGRA → FFV1 → GIF/WebP and ffprobe JSON/count verification, including still-WebP normalization through production code.
- Decode the lossless intermediate and compare exact pixels; compare lossy output timeline, decoded appearance and size without requiring byte-identical compression or changing quality settings.
- Then pin reviewed output hashes in the single manifest, update runtime/fetch/verify/build/package consumers together, and run the real extracted-package smoke test. A normal app build reuses the fixed binary artifact; it must not rebuild FFmpeg every time or silently use development/full tools.
- Ship the matching FFmpeg/libwebp source archives, any patches (currently none), build manifest/script and applicable FFmpeg LGPLv3, libwebp BSD/patent, MinGW runtime and GCC runtime-exception notices. A homepage link alone is insufficient.

Build-06 produces ffmpeg 4,674,048 bytes and ffprobe 4,456,448 bytes. The source/notices/rebuild dependency ZIP is 24,543,122 bytes (SHA-256 e28f195033935cd029d05b391d9f6b0817351d90bc4db6c59bc8826190f2ee98). CLI smoke and production file verification passed; binary/source hashes inside the ZIP were checked. The six matched eight-second profiles produced identical B/C output bytes, but scroll GIF was 8.13% slower by median. A 30-second high-change GIF took 567.21 seconds and FFmpeg sampled private memory peaked at 4.62 GB. Minimal size does not imply uniformly faster encoding or bounded external encoder memory.

The tested working-tree RC ZIP is 92,396,901 bytes; its exact hash and extracted-app success/failure results are recorded in `artifacts/verification/v1.0.0/rc-validation-01/verified-artifact/validation.json` and the execution record. This is not a clean-commit release artifact. The dependency ZIP retains its earlier packaging-time README snapshot unchanged. Current qualification and remaining work are tracked in [the goal document](codex-goal-v1.0.0.md).
