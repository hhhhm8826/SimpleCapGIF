## What's Changed

- Uses a smaller, pinned FFmpeg/ffprobe runtime while keeping GIF/WebP conversion and output verification, with matching sources, licenses, and rebuild instructions included.
- Preserves recording timing during short capture delays and at Stop, and corrects the last GIF frame duration without lowering the selected FPS, resolution, or quality.
- Improves cursor composition to prevent duplicate cursors and trails, reduces estimation-sample copying, and corrects capture coordinates on rotated monitors.
- Separates cancellation from capture failures, attempts verified partial saves after interruptions, and offers retry or another output folder when saving fails.
- Shows converting and file-verification stages in the existing toolbar, supports cancellation while saving, and prevents callbacks from previous attempts from changing the current status.
- Improves temporary-file cleanup and recovery retention, including cancellation during verification and WebP finalization.
- Validates the actual portable ZIP before publication and rejects missing or modified bundled runtime files without falling back to development tools.

Long, rapidly changing GIFs can still take minutes to save and use several GB of memory. Encoding speed varies by workload; this release does not claim a general game-performance improvement.

**Full Changelog**: https://github.com/hhhhm8826/SimpleCapGIF/compare/v0.3.1...v1.0.0
