## What's Changed

- Fixes recordings that could stop right after starting on PCs with few CPU cores, with a message to lower the resolution or FPS even when the PC could handle the selected settings. Reading FFmpeg's output no longer delays writing recorded frames.
- Stops the background FFmpeg process used for size estimates when an estimate is canceled or fails.

Recording quality, FPS, resolution, and the limit for detecting real slowdowns are unchanged.

**Full Changelog**: https://github.com/hhhhm8826/SimpleCapGIF/compare/v1.0.0...v1.0.1
