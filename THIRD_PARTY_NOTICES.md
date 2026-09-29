# Third-Party Notices

SimpleCapGIF 자체 소스 코드는 MIT License로 배포됩니다. 아래 구성 요소는 각각의 라이선스를 따릅니다.

## FFmpeg and libwebp

- Runtime: `n8.1.2-31-g8c9502e9b0-SimpleCapGIF-minimal-1` (FFmpeg/ffprobe).
- FFmpeg source commit: `8c9502e9b048e21e1cae96477e338ac0635645ba`.
- libwebp source commit: `733c91e461c18cf1127c9ed0a80dccbcfed599d3`.
- Compiler: Ubuntu MinGW GCC 13.2.0, generic x86-64 with runtime CPU dispatch.
- Pinned source/tool/build/output manifest: `resources/ffmpeg/manifest.json` in the portable package; `dependencies/ffmpeg-minimal.json` in the repository.
- FFmpeg license: LGPLv3; complete LGPLv3 text is `resources/ffmpeg/LICENSE.txt`, with referenced GPLv3 terms under `resources/ffmpeg/licenses`.
- libwebp: BSD license, AUTHORS and PATENTS notices under `resources/ffmpeg/licenses`.
- MinGW runtime copyright and GCC runtime-exception/copyright notices are also included under `resources/ffmpeg/licenses`.

The package includes the actual corresponding FFmpeg and libwebp source archives in `resources/ffmpeg/sources`, and build-input manifest, rebuild script and instructions in `resources/ffmpeg/rebuild`. No source patches are applied. Source/tool archives are hash-pinned. Rebuild instructions describe the host/tool dependencies; bit-identical reproduction has not been verified.

The build excludes `--enable-gpl`, `--enable-nonfree`, x264 and x265. Required FFV1, GIF, animated WebP, palette/scaling filters and ffprobe verification remain enabled. The exact configuration can be inspected with the included `ffmpeg.exe -version`. Imported DLLs in the qualified candidate are Windows system components: bcrypt.dll, KERNEL32.dll, msvcrt.dll and SHELL32.dll.

FFmpeg and libwebp are separate works; SimpleCapGIF's MIT license does not replace their terms. The full reference FFmpeg used only for test fixture generation/comparison is not included in the portable ZIP.

## Vortice.Windows

- Packages: `Vortice.Direct3D11` 3.8.3, `Vortice.DXGI` 3.8.3
- Source: <https://github.com/amerkoleci/Vortice.Windows>
- License: MIT

## xUnit.net and coverlet

테스트에서 xUnit.net(Apache-2.0)과 coverlet(MIT)을 사용합니다. 이 테스트 도구는 최종 Portable ZIP에 포함되지 않습니다.
