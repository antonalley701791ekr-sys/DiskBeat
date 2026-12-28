# DiskBeat

[简体中文](README.md) · **English** · [Live demo](https://antonalley701791ekr-sys.github.io/DiskBeat/?lang=en) · [Download for Windows](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/latest) · [Changelog](CHANGELOG.en.md) · [MIT](LICENSE)

**Turn the drive bars in Windows File Explorer into a music visualizer.** A drum hits on C:, a bass string vibrates on D:, and your other drives play along. Only one drive? Add virtual ones for the rest of the band.

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/diskband-en.png">
  <img src="docs/diskband-en.gif" alt="Six example drives respond to simulated music. The kick pulses, bass strings move and piano keys light up.">
</picture>

**[Try an 8-second beat in your browser →](https://antonalley701791ekr-sys.github.io/DiskBeat/?lang=en)** The demo starts silent. Click **Play 8s beat** to hear a rhythm generated on your device, or **Choose audio** to play your own song. Switch between Disk Band and the [default Windows theme](#windows-theme). The browser approximates the spectrum on six sample drives. No install, uploads or access to your drives.

**Your files, drive labels and disk space stay untouched.** Press `Ctrl + Alt + F9` to pause and see real capacities. DiskBeat analyzes playback locally, without a microphone or recording.

## Download and run

| Windows architecture | Portable ZIP | MSI installer (wizard language) |
| --- | --- | --- |
| x64 (most PCs) | [Download ZIP](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x64-portable.zip) | [English](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x64-en-US.msi) · [简体中文](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x64.msi) |
| x86 (32-bit) | [Download ZIP](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x86-portable.zip) | [English](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x86-en-US.msi) · [简体中文](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x86.msi) |

On most PCs, choose the **x64 portable ZIP**, extract it and run `DiskBeat.exe`. All packages include the runtime. Quit the old version from the tray before upgrading.

1. On first launch, click **Silent rehearsal · 8 s** in **Quick start**. All six instruments react without playing audio or requiring an Explorer window.
2. To get the look shown above, set **Drive theme → Disk Band**. To keep your usual drive icons, leave it on **Windows**.
3. Click **Open This PC**, choose **View → Tiles**, then play music. Double-click the tray icon to reopen settings.

New profiles leave Explorer's view and device order alone. Automatic Tiles view and hiding other devices are opt-in under **General**. Upgrades keep your saved choices.

<details>
<summary>Switching from ZIP to MSI, upgrades, uninstalling and SHA-256 verification</summary>

- **Folder and language:** The MSI installs for your Windows account. The default is `%LOCALAPPDATA%\DiskBeat`. Enter the full path or click **Change** to choose a dedicated folder you can write to, such as `D:\Apps\DiskBeat`. The download language applies to the wizard only. The app defaults to your system language; switch under **General → Interface language**.
- **Switching from ZIP to MSI:** Both copies use `%LOCALAPPDATA%\DiskBeat\settings.json`, but Windows startup still points to the original program. Turn off **General → Start when I sign in to Windows** in the original copy, then right-click the tray icon and choose **Exit DiskBeat**. Install the MSI outside the extracted ZIP folder. Launch the new copy from the Start menu and turn startup back on if needed.
- **Startup conflict after moving folders?** Closing settings alone leaves DiskBeat running. Exit the new copy from the tray. In the original copy, clear the checkbox above if it is checked. Exit it from the tray, then reopen the new copy and turn startup on. If you moved the portable copy, you can put it back in its original folder first. Do not run or delete a startup command you don't recognize.
- **Upgrading or uninstalling the MSI:** Upgrades prefill the previous folder. Turn off startup before uninstalling from **Apps** in Windows Settings. Your profile stays in place.

To verify a download, run `Get-FileHash .\DiskBeat-1.4.0-win-x64-portable.zip -Algorithm SHA256` in PowerShell, substituting your file name. Compare the result with [SHA256SUMS.txt](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/SHA256SUMS.txt).

</details>

## Disk Band

Choose **Settings → Appearance → Drive theme → Disk Band**. Play music to preview kick, bass, vocals, cymbals, piano and electric guitar at once. Disk Band works with all 10 visualization modes. The Windows appearance remains the default.

The rehearsal in **Quick start** only affects that page. To test the drives in Explorer too, run **Silent rehearsal · 8 s** in **Appearance** while Disk Band is enabled. Watch the kick strike, the bass sustain and the cymbals join in. You can stop at any time.

**The band stays visible when the music stops.** By default, the icons, names and bar textures remain still. Real drives show their actual capacity; virtual drives show their configured values. Uncheck **Keep Disk Band visible when music stops** to restore the original appearance after silence.

**Show instrument names** is independent. Titles such as “Kick (C:)” and “Bass · Work (D:)” keep the letter and any custom label without renaming a drive. Turn off names, bar animation and text animation for an icons-only view.

[Disk Band design notes: artwork, audio features, animation and display aliases (Chinese)](docs/diskband.md)

- In **Appearance → Assign instruments**, pick a part for each physical or virtual drive. Auto cycles through the lineup above. To fill out the band, add virtual drives under **Drives**. They never mount new volumes.
- Leave the frequency role on Auto to follow spectral energy, attack and sustain. Explicit bands, channels and special roles retain their existing signal and change only their look. These are real-time estimates, not isolated stems. Several instruments may respond together.
- Pausing DiskBeat or switching back to Windows restores the original appearance without clearing your assignments.

## Windows theme

Prefer the original drive icons? Keep the default **Windows** theme and **Music spectrum** mode. The bars and free-space values move with the music.

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/diskbeat-en.png">
  <img src="docs/diskbeat-en.gif" alt="Music spectrum demo: the bars and free-space values on four sample drives move to the kick drum, bass, vocals, and treble.">
</picture>

*Music spectrum mode with simulated audio levels and sample drives.*

## Modes to try

- **Stereo:** Adjacent drives alternate between the left and right channels, so you can see sounds move across the stereo field.
- **Wave:** Beats travel from drive to drive in letter order. Adjust the direction and delay to change how the wave moves.
- **Space conservation:** Watch the free-space numbers rise and fall while their total across all participating drives stays accurate to the byte.

DiskBeat has 10 modes. Assign frequency bands to individual drives, tune sensitivity and bass boost, or set how quickly the bars return to normal when the music stops. You can also rotate through modes on a timer.

## Controls and troubleshooting

| Default shortcut | Action |
| --- | --- |
| `Ctrl + Alt + F7` | Pause or resume. You can change the function key in settings. |
| `Ctrl + Alt + F8` | Show or hide outlines around drive tiles, bars, and text. |
| `Ctrl + Alt + F9` | Restore the real free-space values and pause. |
| `Ctrl + Alt + F10` | Quit DiskBeat. Closing the settings window leaves it running in the system tray. |

- **The MSI closes immediately.** Search for DiskBeat in the Start menu first. If installation failed, check the log path on the installer error screen. If the wizard never opens, run `msiexec /i "DiskBeat-1.4.0-win-x64-en-US.msi" /L*V "%TEMP%\DiskBeat-install.log"` in Command Prompt in the download folder, substituting your MSI filename. Redact usernames and personal paths before sharing errors.
- **The music is playing but the bars aren't moving.** Select **Quick start → No movement?** or open **Diagnostics**. Check the Audio, This PC and Animation rows. If the signal is below the noise gate, lower **Noise gate** under **Audio**. If there's no signal, check the output device. After switching headphones, try **Reconnect**.
- **Settings are temporarily read-only.** If your profile was locked or inaccessible at startup, changes stay in memory so defaults cannot overwrite it. Restore access, quit DiskBeat from the tray and restart it.
- **Cloud or optical drives are missing.** Under **General**, turn off **Show only disks and move them first under Devices and drives**. You can also disable the automatic switch to Tiles view.
- **The bars don't line up.** Under **Diagnostics**, turn on the outlines to check placement, then use **Manual calibration**. After resizing the window or changing display scaling, wait for Explorer to finish rearranging the tiles before calibrating.

Still stuck? Reproduce the problem and choose **Diagnostics → Preview report**. Review the text, then use **Copy report** to paste it into a [bug report](https://github.com/antonalley701791ekr-sys/DiskBeat/issues/new?template=bug.yml) yourself. It omits drive letters, labels, capacities, device names and personal paths. Nothing is sent automatically. The preview stays fixed until you select **Refresh snapshot** or reopen it.

## Data and privacy

DiskBeat analyzes playback through WASAPI loopback, not your microphone. It processes audio in memory and does not save recordings. Settings and calibration data stay in `%LOCALAPPDATA%\DiskBeat\settings.json`. You don't need to upload that file when reporting an issue. Hide drive labels, personal paths, and device details in any screenshots you share.

## System requirements

DiskBeat needs Windows File Explorer with **This PC** in **Tiles** view. The following notes apply to **v1.4.0**.

| Windows version | Download | What we've tested |
| --- | --- | --- |
| Windows 10 22H2 (64-bit, build 19045) | `win-x64` | Both 64-bit and 32-bit processes passed all 12,200 automated checks on this system. |
| Windows 10 22H2 (32-bit) | `win-x86` | A 32-bit build is available. We haven't tested it on a 32-bit installation of Windows. |
| Windows 11 (x64, including 24H2 and 25H2) | `win-x64` | .NET 10 supports these versions. We haven't verified how the overlays appear in Explorer on them. |

Not sure which version you have? Open **Settings → System → About**. Check **System type** and the **Version** under **Windows specifications**.

There is no native ARM64 build. Earlier Windows 10 versions are unverified. Windows 7, 8, 8.1, macOS, and Linux are not supported. Microsoft's [.NET 10 supported OS list](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md) covers the runtime, not DiskBeat's integration with Explorer.

## Help improve DiskBeat

[Report a problem or suggest a feature](https://github.com/antonalley701791ekr-sys/DiskBeat/issues/new/choose) · [Contributing and Windows test checklist](CONTRIBUTING.md#english)

## Build from source

[![Windows CI](https://github.com/antonalley701791ekr-sys/DiskBeat/actions/workflows/windows.yml/badge.svg)](https://github.com/antonalley701791ekr-sys/DiskBeat/actions/workflows/windows.yml)

Install the .NET 10 SDK on Windows. From the repository root, run these commands to build the solution, run the tests, and open the settings window:

```powershell
dotnet build .\DiskBeat.sln -c Release
dotnet run --project .\tests\DiskBeat.Tests -c Release --no-build
dotnet run --project .\src\DiskBeat -c Release --no-build -- --settings
```

To build a single-file executable, use the publish command for your architecture. To build MSI installers for both architectures, run the last command instead.

```powershell
dotnet publish .\src\DiskBeat -c Release -p:PublishProfile=WinX64
dotnet publish .\src\DiskBeat -c Release -p:PublishProfile=WinX86
.\installer\build.ps1
```

Builds go into `publish/`. The script installs WiX and its UI extension locally on first use. The default wizard is in Simplified Chinese. For an English wizard, use `.\installer\build.ps1 -Culture en-US`. The `tools/ExplorerInspector` utility is for diagnosing Explorer layouts during development. It's not required to run DiskBeat.

To build all six packages from a clean checkout, run `pwsh -File .\installer\package.ps1` in PowerShell 7. It checks the embedded Git revision, architecture, contents and download links in both READMEs, then writes the packages and SHA-256 manifest to `publish/<version>/release/`. It does not upload anything.

## License

DiskBeat is available under the [MIT license](LICENSE). Bundled components, including .NET and NAudio, have their own [licenses and notices](licenses/). See the [changelog](CHANGELOG.en.md) for version history, known limitations, and details about the archived source code.
