<p align="center">
  <img src="images/simplecapgif-logo.png" alt="SimpleCapGIF logo" width="144">
</p>

<h1 align="center">SimpleCapGIF</h1>

<p align="center">
  English | <a href="README.ko-KR.md">한국어</a>
</p>

SimpleCapGIF is a minimal region recorder for GIF and Animated WebP on Windows 10/11 x64. Select an area, press Record, then Stop; the result is saved directly to your chosen folder without an editor or upload step.

<p align="center">
  <img src="images/simplecapgif-app.png" alt="SimpleCapGIF two-row recording toolbar" width="720">
</p>

The repository currently builds an unpublished 1.0.0-rc.1 candidate. Game/GPU and clean-Windows qualification is still pending.

## Get started

1. Download and extract `SimpleCapGIF-v<version>-win-x64.zip`. Keep the `resources` folder next to `SimpleCapGIF.exe`.
2. Run `SimpleCapGIF.exe`. On first launch, choose a save folder. Canceling closes the app.
3. Drag inside the black border to move the region, or use the eight handles to resize it.
4. Choose GIF/WebP, output size, and FPS from the second toolbar row.
5. Press the circular Record icon, then the square Stop icon in the same position. The animation is saved automatically.

## Controls

- **Capture area:** Drag inside the black border to move it and use the eight handles to resize it. **Full screen** captures the active monitor; returning restores the previous selection. In full-screen mode and while recording, the border passes mouse input through so you can control the captured app beneath it.
- **Output:** Choose GIF/WebP, output size, and FPS.
- **Resolution presets:** Resize the selected area to the exact physical-pixel size shown. Manual resizing switches to **Original**; moving the area keeps the preset.
- **Record and save:** Use the circular button or the configured global hotkey (**Alt+F9** by default) to start. Use the square button or press the same hotkey again to stop and save automatically.
- **Capture performance:** If capture throughput remains below 90% of the selected FPS, the toolbar shows actual/target FPS. The saved animation keeps the real recording duration, and recording may stop if throughput becomes excessively slow.
- **Cancel without saving:** Press **Ctrl+Shift+F11**, right-click Stop, or press **Esc** while SimpleCapGIF has focus.
- **Recording settings:** Use the gear menu to configure the cursor, start delay, global hotkey, and optional automatic stop and save after 3, 5, 10, 15, or 30 seconds. The default is manual stop.
- **Files:** **Location** changes the save folder and **Folder** opens it. Click the completion message within five seconds to open the saved file; WebP opens in Microsoft Edge.
- **Repeat recording:** Record or the same hotkey starts again immediately from the completion screen, keeping your area, options and configured start delay.
- **Recent result:** The gear menu and completion message's right-click menu can open the latest successful file, copy the file, or copy its path. With the app focused in selection/completion mode, **Ctrl+C** copies the file and **Ctrl+Shift+C** copies its path. Editing controls keep their normal copy behavior. The result is remembered only until the app exits.
- **Completion notices:** Clipboard or settings errors appear in the toolbar; the saved file remains available. Automatic file copying retries briefly when busy and stops if the clipboard changes. Use the result menu to retry. This copies a file, not a still image, and paste support depends on the receiving app.
- **Hotkey compatibility:** Choose Alt+F9, Ctrl+Shift+R, or Off. Legacy F12 settings try Ctrl+Shift+R and become Off if registration fails. Ctrl+Shift+F11 is the cancel shortcut. Any key may conflict with another app; toolbar buttons remain available.

The last custom region's position and physical-pixel size are restored on restart, even if you did not record. Full screen does not replace that region. If its monitor cannot be uniquely identified, the prior size is centered on the current cursor monitor (or the primary monitor). Resolution changes keep the region within the available display.

Saving shows converting and file-verification stages. Cancel remains available during encoding; a new recording starts after saving finishes. If a system interruption leaves valid recorded data, the app attempts a partial save and reports its shorter duration and interruption. A failed final save offers retry, another folder, or discard for the current recording.

## Languages

The app follows the Windows UI language when it starts. It supports English, Korean, Japanese, Simplified Chinese, Traditional Chinese, Brazilian Portuguese, Spanish, German, and French. Unsupported languages fall back to English.

## Storage and privacy

- Settings: `%LocalAppData%\SimpleCapGIF\settings.json`
- Monitor identification used for region restoration stays in local settings.
- Temporary recording data: `%LocalAppData%\SimpleCapGIF\Temp\{session-id}`
- The initial folder picker opens at `%USERPROFILE%\Pictures\SimpleCapGIF` when no saved location exists.
- Screen pixels and user-file contents are not written to logs.

Inactive recoverable temporary sessions are retained for up to 24 hours, limited to three sessions and 16 GiB total. This is temporary retention, not a recording history or automatic restore feature. Explicit cancellation discards the current session and keeps earlier successful files.

## Limitations

- A capture region must fit entirely within one monitor.
- Audio, webcam capture, window tracking, editing, and MP4 export are not included.
- You can record a display with HDR turned on. SimpleCapGIF automatically adjusts very bright areas for GIF and WebP so they are less likely to look washed out or lose detail. The saved file is SDR.
- Long, rapidly changing GIFs can take minutes to save and use several GB of memory. The 30 MB estimate is a warning, not a guaranteed size limit.
- DRM-protected content may appear black.

## License and development

SimpleCapGIF is released under the [MIT License](LICENSE). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for FFmpeg and other bundled components.

For building, testing, packaging, architecture, and localization contributions, see [DEVELOPMENT.md](DEVELOPMENT.md).
