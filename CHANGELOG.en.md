# DiskBeat changelog

🌐 [简体中文](CHANGELOG.md) | **English** · [Back to the README](README.en.md)

Select a version number to download its files and checksums. `1.1.1-updated` is a separate experimental build. The app still reports its version as `1.1.1`.

## Unreleased

- General now flags a conflicting startup entry before you click and explains how to switch copies. DiskBeat only manages the startup command for the current copy and no longer overwrites non-string values with the same name.

## [1.4.0](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.4.0) · Live diagnostics and profile protection

- Select **Quick start → No movement?** to check playback, visible drives and animation independently. Get specific steps for disconnected devices, quiet audio below the noise gate, Explorer view, missing bars and paused animation. Silent tests are flagged separately from real playback.
- Preview, refresh and copy a report in **Diagnostics**. Only the reviewed text is copied, without device names, drive letters, volume labels, capacities or paths. Nothing is submitted automatically. If the clipboard is busy, the text stays selected for manual copying.
- Fixed a case where autosave could replace a profile after a startup file lock cleared. When the profile is unreadable, changes stay in memory. Restore file access and restart to load the original settings.

## [1.3.0](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.3.0) · Quick start and on-demand audio

- New installations open **Quick start** instead of starting invisibly in the tray. Try all six instruments for eight seconds without a song or an Explorer window. The preview never replaces live audio in Explorer.
- New and reset profiles leave Explorer's view, device visibility and sort order alone. Set **View → Tiles** in This PC or opt into automatic switching. Saved preferences are preserved on upgrade.
- DiskBeat releases its audio capture session when neither an active overlay nor a live meter needs it. Settings now suggest **View → Tiles** when This PC is open in another view.

## [1.2.0](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.2.0) · Disk Band

- Choose **Settings → Appearance → Drive theme → Disk Band** to assign kick, bass, vocals, cymbals, piano or electric guitar to real and virtual drives. The theme works with all 10 modes. Windows remains the default.
- Instrument icons and capacity bars respond to attacks, sustained notes and changes in the spectrum. Select **Silent rehearsal · 8 s** to preview all six without playing music.
- When music stops, the instruments stay visible by default and the bars return to actual or configured capacity. You can hide instrument names separately. DiskBeat never renames a drive.

## [1.1.4](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.4) · Choose the MSI installation folder

- Browse for a folder or type the full path. Upgrades prefill the previous folder. The final screen shows where DiskBeat was installed and lets you open settings.
- Failed installations show the Windows Installer log location. Upgrades now remove the previous version inside the transaction so Windows Installer can restore it on rollback.

## [1.1.3](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.3) · Keep the animation running while dragging Explorer

- Audio capture and animation now continue while you move the Explorer window. The bars and free-space numbers on both real and virtual drives keep moving with the music.
- While you drag, DiskBeat keeps drawing but pauses screen color sampling, mouse hit testing, and calibration. Dragging the title bar no longer counts as clicking a drive.
- The overlays still move with Explorer as they did in 1.1.2. If the view size, scroll position, or display scaling changes, DiskBeat waits for a fresh layout before drawing at the new coordinates.

## [1.1.2](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.2) · Keep overlays aligned with Explorer

- Device masks, drive bars, and virtual drives now use child windows attached to Explorer's content area. Windows moves and clips them with the view instead of relying on a timer to catch up.
- DiskBeat reuses overlays based on their positions within the view and discards stale layout readings. This prevents masks from disappearing during long drags or when you release the mouse.
- **Known limitation:** The animation holds its last frame while you drag. Use 1.1.3 for live animation during a drag.

## [1.1.1-updated](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.1-updated) · Experimental drag tracking

- While you drag, DiskBeat keeps the last frame visible and shifts the overlays by the distance the window has moved. It reads the drive layout again when you release the mouse.
- This revision of 1.1.1 is available only as portable ZIPs for x64 and x86. The internal version number is unchanged.
- **Known limitation:** Moving the window quickly can briefly expose the original icons. Version 1.1.2 attaches overlays to the view, and 1.1.3 restores live animation during a drag.

## [1.1.1](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.1) · Reduce flicker when switching windows

- Improved overlay ordering when you switch between Explorer and other apps. Cloud and optical drive icons are less likely to flash into view when Explorer regains focus.
- The portable build briefly keeps the last verified layout after a focus change, while Explorer may still be returning an incomplete list of devices.
- **Build note:** The MSI predates the portable build, so their contents differ. The later drag-tracking experiment is available separately as 1.1.1-updated.

## [1.1.0](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.0) · Set capacity per virtual drive and install on x86 or x64

- Set each virtual drive's capacity independently from 1 to 65,536 GB. Drives without an override keep using the shared value.
- When the music stops, real drives show their actual free space and virtual drives keep their configured values. Changing the number of virtual drives now reuses existing masks.
- Added x86 builds and per-user MSI installers. Both x64 and x86 are available as portable ZIPs and installers.

## [1.0.0](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.0.0) · First archived release

- Animate drive bars and free-space numbers in File Explorer's **This PC → Tiles** view using the audio playing on your computer.
- Choose from 10 modes, including Music spectrum, Stereo, Wave, and Space conservation. Assign frequency bands to individual drives and adjust sensitivity.
- Added virtual drives, masks for other devices, system tray controls, and manual calibration. Virtual drives are visual only. They do not mount volumes or write data to disk.
- Only the x64 portable ZIP is archived for this version. No x86 build or MSI is available.

## Archive and verification

- `1.0.0` and `1.1.1-updated` came from saved source snapshots. `1.1.3` was the current source when the archive was assembled. The source for `1.1.0`, `1.1.1`, and `1.1.2` was reconstructed from neighboring versions and preserved release files, with tests adapted to each version's behavior. The tags document the archive, not the original commit history.
- All six versions built and passed their default tests on Windows with .NET SDK 10.0.405. Across all 11 portable builds, the rebuilt `DiskBeat.dll` matched the main assembly in the corresponding original executable byte for byte. This comparison does not establish that the entire EXE, MSI, or test suite is identical.
- Each portable ZIP includes the original `DiskBeat.exe` and license files. The original MSIs are preserved. For `1.1.1`, the source matches the portable build rather than the earlier MSI. Every release includes `SHA256SUMS.txt`.
