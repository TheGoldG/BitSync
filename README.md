# BitSync

[![Latest Release](https://img.shields.io/github/v/release/TheGoldG/BitSync?label=Download&color=2ea44f)](https://github.com/TheGoldG/BitSync/releases/latest)
[![Build & Test](https://github.com/TheGoldG/BitSync/actions/workflows/build.yml/badge.svg)](https://github.com/TheGoldG/BitSync/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6.svg)](#requirements)

**Automatic sample-rate and bit-depth switching for Apple Music on Windows.**

Apple Music for Windows streams Lossless and Hi-Res Lossless audio (up to `24-bit / 192 kHz`), but plays through Windows Shared Mode instead of WASAPI Exclusive Mode—meaning Windows resamples everything to your playback device's fixed format unless you manually change it in Sound Settings for every track.

**BitSync** runs quietly in your system tray, detects the active track's format from Apple Music, and switches your Windows playback device automatically.

---

## Download & Quick Start

No Git, no .NET runtime, and no installation required:

1. Download **`BitSync.exe`** from the **[Latest Release](https://github.com/TheGoldG/BitSync/releases/latest)**.
2. Double-click `BitSync.exe` to launch it in your Windows system tray.
   - *Note: Because `BitSync.exe` is an unsigned open-source app, Windows SmartScreen may show a warning on first launch—click **More info → Run anyway**.*
3. Open **Apple Music** with **Lossless / Hi-Res Lossless** enabled (*Settings → Playback*) and play a track.
4. *(Optional)* Right-click the BitSync tray icon and enable **Start with Windows** so it launches automatically when you sign in.

---

## Screenshots

| System Tray Menu | Format Change Toast |
| :---: | :---: |
| ![BitSync System Tray Menu](Assets/screenshot-tray-menu.png) | ![BitSync Format Toast](Assets/screenshot-toast.png) |

---

## Requirements

- **Windows 10** (build 19041+) or **Windows 11**
- **Apple Music for Windows** (Microsoft Store) with **Lossless / Hi-Res Lossless** enabled in *Settings → Playback*

---

## Features

- **Automatic Format Switching:** Matches your playback device's sample rate and bit depth (`16-bit / 44.1 kHz` through `24-bit / 192 kHz`) as tracks change in Apple Music.
- **Smart Sample-Rate Fallback:** If your DAC doesn't support a track's native rate, BitSync steps down along integer multiples within the same clock family (`192 → 96 → 48 kHz`, `176.4 → 88.2 → 44.1 kHz`) to avoid non-integer resampling.
- **USB DAC Container Handling:** Automatically falls back between `24-bit` and `32-bit` `WAVEFORMATEXTENSIBLE` containers (and standard PCM for `16-bit`) for broad USB DAC driver compatibility.
- **DAC Hot-Plug & Output Switching:** Listens to Windows Core Audio endpoint events (`IMMNotificationClient`) so plugging in a USB DAC or switching outputs immediately updates the tray and re-applies the active track's format.
- **Target Output Device Filter:** Switch whichever device is the Windows default, or lock BitSync to a specific DAC so Bluetooth headsets and monitor speakers are left untouched.
- **Restore Format on Idle / Exit:** Optionally revert your device to a baseline format (e.g. `24-bit / 48 kHz`) after a 5-second pause grace period or when exiting BitSync.
- **Manual Quick-Switch Presets:** Switch your default output directly to `44.1`–`192 kHz` from the tray menu.
- **Fast Native COM UI Automation + Disk Cache:** Uses `UIAutomationCore` (`Interop.UIAutomationClient`) with batched `CacheRequest` queries scoped to Apple Music's transport bar and caches exact track formats to disk for instant repeat switching.
- **Dolby Atmos & AAC Recognition:** Recognizes non-lossless badges cleanly instead of repeatedly retrying UI scans.
- **Themed Tray UI & DPI-Aware Toast:** Adapts to Windows Dark/Light mode with a sleek two-line format + track toast popup, **Start with Windows** toggle, and an activity log window with Copy/Clear controls.

---

## Tray Menu Reference

| Menu Item | Description |
| --- | --- |
| **Track / Device** | Live display of the active Apple Music track and current Windows output format. |
| **Auto-Switch Enabled** | Pause or resume automatic format switching. |
| **Switch Bit Depth (16/24-bit)** | Toggle whether bit depth changes alongside sample rate (some DACs prefer staying at 24-bit). |
| **Smart Sample-Rate Fallback** | Step down by integer multiples (`192 → 96 → 48 kHz`, `176.4 → 88.2 → 44.1 kHz`) when a DAC rejects the native rate. |
| **Inspect Lossless Badge Flyout** | Briefly invokes Apple Music's Lossless badge when `kHz` isn't exposed directly, then dismisses it without stealing focus. |
| **Show Format Toast** | Toggle the themed on-screen format + track toast popup. |
| **Start with Windows** | Add or remove BitSync from `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. |
| **Target Output Device** | Switch any active Windows default device, or lock switching to a specific DAC/endpoint. |
| **Manual Switch** | Quick-switch the default playback device to common formats (`16/44.1` through `24/192 kHz`). |
| **Restore Format on Idle/Exit** | Revert to a chosen baseline format (e.g. `24-bit / 48 kHz`) when paused or exiting. |
| **Re-detect Current Track** | Clears the current track's cached entry and forces a fresh UIA scan. |
| **Clear Track Cache** | Clears all persisted track format entries. |
| **View Activity Log** | Opens the live log window (also accessible by double-clicking the tray icon) with Copy & Clear buttons. |

---

## Troubleshooting

- **Track format isn't detected:** Make sure Apple Music isn't minimized to the system tray (Windows UI Automation cannot read a hidden window's controls) and that **Inspect Lossless Badge Flyout** is enabled in the tray menu.
- **Wrong format cached for a track:** Click **Re-detect Current Track** in the tray menu to clear that track's cache entry and re-scan.
- **DAC doesn't switch to 192 kHz / 176.4 kHz:** Keep **Smart Sample-Rate Fallback** enabled so BitSync automatically falls back to `96 kHz` / `88.2 kHz` or `48 kHz` / `44.1 kHz`. Check **View Activity Log** to see the exact Core Audio result.

---

## Configuration & Cache Files

Settings and cached track formats are stored atomically in:

- `%AppData%\BitSync\settings.json`
- `%AppData%\BitSync\track-cache.json`

*(If upgrading from an older `AppleMusicAudioSwitcher` build, existing files in `%AppData%\AppleMusicAudioSwitcher\` are migrated automatically on first launch.)*

---

<details>
<summary><strong>For Developers: Building from Source & Project Structure</strong></summary>

### Prerequisites
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10/11

### Build, Test & Publish

```powershell
git clone https://github.com/TheGoldG/BitSync.git
cd BitSync

dotnet build BitSync.sln -c Release
dotnet test BitSync.Tests/BitSync.Tests.csproj -c Release
dotnet run --project BitSync.csproj -c Release
```

To build a standalone single-file `dist\BitSync.exe` and create a Desktop shortcut:

```powershell
.\build-exe.ps1
```

### Project Structure

```text
BitSync/
├── BitSync.sln                   # Solution file
├── BitSync.csproj                # Windows tray app (WinForms + Interop.UIAutomationClient)
├── Program.cs                    # Single-instance entry point
├── Audio/
│   └── CoreAudioInterop.cs       # IMMDeviceEnumerator, IMMNotificationClient, IPolicyConfig switching
├── Media/
│   ├── AppleMusicWatcher.cs      # Windows SMTC session & track watcher
│   └── AppleMusicUiaReader.cs    # Native COM UI Automation reader + disk cache
├── Settings/
│   ├── AppSettings.cs            # Atomic JSON config persistence + legacy migration
│   └── StartupManager.cs         # HKCU Run startup toggle
├── Tray/
│   ├── TrayApplicationContext.cs # System tray menu, orchestration, log window
│   ├── FormatToastForm.cs        # DPI-aware themed format + track toast
│   └── ThemeManager.cs           # Windows Dark/Light mode palette & custom menu renderer
├── BitSync.Core/                 # Platform-independent models, FormatParser, SampleRateFallback
├── BitSync.Tests/                # xUnit unit tests
└── build-exe.ps1                 # Single-file publish + Desktop shortcut script
```

</details>

---

## License

Released under the [MIT License](LICENSE).
