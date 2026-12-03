<div align="center">

<img src="Assets/logo.png" alt="BitSync Logo" width="128" height="128" />

# BitSync

**Automatic sample-rate and bit-depth switching for Apple Music on Windows.**

[![Latest Release](https://img.shields.io/github/v/release/TheGoldG/BitSync?style=for-the-badge&label=Download&color=2ea44f)](https://github.com/TheGoldG/BitSync/releases/latest)
[![Build & Test](https://img.shields.io/github/actions/workflow/status/TheGoldG/BitSync/build.yml?style=for-the-badge&label=Build%20%26%20Test)](https://github.com/TheGoldG/BitSync/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue?style=for-the-badge)](LICENSE)
[![Platform: Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=for-the-badge&logo=windows&logoColor=white)](#requirements)

[Download](#-download--quick-start) · [Screenshots](#-screenshots) · [Features](#-features) · [Tray Menu](#-tray-menu-reference) · [Troubleshooting](#-troubleshooting)

</div>

---

Apple Music for Windows streams Lossless and Hi-Res Lossless audio (up to `24-bit / 192 kHz`), but plays through Windows Shared Mode instead of WASAPI Exclusive Mode—meaning Windows resamples everything to your playback device's fixed format unless you manually change it in Sound Settings for every track.

**BitSync** runs quietly in your system tray, detects the active track's format from Apple Music, and switches your Windows playback device automatically.

---

## 🚀 Download & Quick Start

No Git, no .NET runtime, and no installation required:

1. Download **`BitSync.exe`** from the **[Latest Release](https://github.com/TheGoldG/BitSync/releases/latest)**.
2. Double-click `BitSync.exe` to launch it in your Windows system tray.
3. Open **Apple Music** with **Lossless / Hi-Res Lossless** enabled (*Settings → Playback*) and play a track.
4. *(Optional)* Right-click the BitSync tray icon and enable **Start with Windows** so it launches automatically when you sign in.

> [!NOTE]
> Because `BitSync.exe` is an unsigned open-source app, Windows SmartScreen may show a warning on first launch—click **More info → Run anyway**.

---

## 📸 Screenshots

| System Tray Menu | Format Change Toast |
| :---: | :---: |
| ![BitSync System Tray Menu](Assets/screenshot-tray-menu.png) | ![BitSync Format Toast](Assets/screenshot-toast.png) |

### 🎨 Dynamic Tray Icons

When **Dynamic Tray Icon (Live kHz)** is enabled, BitSync shows the active sample rate, quality tier, and bit depth at a glance:

| Icon | Format / State | Meaning |
| :---: | :--- | :--- |
| <img src="Assets/badge-16-44.png" width="32" height="32" alt="16-bit / 44.1 kHz" /> | **16-bit / 44.1 kHz** | Standard Lossless (`≤ 48 kHz`), **16-bit** (no bottom bar) |
| <img src="Assets/badge-24-48.png" width="32" height="32" alt="24-bit / 48 kHz" /> | **24-bit / 48 kHz** | Standard Lossless (`≤ 48 kHz`), **24-bit / 32-bit** (underline bar) |
| <img src="Assets/badge-24-96.png" width="32" height="32" alt="24-bit / 96 kHz" /> | **24-bit / 96 kHz** | Hi-Res Lossless (`> 48 kHz`), **24-bit / 32-bit** (gold badge + underline) |
| <img src="Assets/badge-24-192.png" width="32" height="32" alt="24-bit / 192 kHz" /> | **24-bit / 192 kHz** | Hi-Res Lossless (`> 48 kHz`), **24-bit / 32-bit** (gold badge + underline) |
| <img src="Assets/badge-paused.png" width="32" height="32" alt="Paused" /> | **Auto-Switch Paused** | Slate badge when **Auto-Switch Enabled** is unchecked |

---

## 💻 Requirements

- **Windows 10** (build 19041+) or **Windows 11**
- **Apple Music for Windows** (Microsoft Store) with **Lossless / Hi-Res Lossless** enabled in *Settings → Playback*

---

## ✨ Features

- **Automatic Format Switching:** Matches your playback device's sample rate and bit depth (`16-bit / 44.1 kHz` through `24-bit / 192 kHz`) as tracks change in Apple Music.
- **Dynamic Live kHz Tray Icon:** Displays the active sample rate (`44`, `48`, `88`, `96`, `176`, `192`) directly in your system tray with distinct Hi-Res Gold, Lossless Crimson, and Paused Slate badges (or toggle back to the classic Liquid Glass icon).
- **Smart Sample-Rate Fallback & Max Rate Cap:** Steps down along integer multiples within the same clock family (`192 → 96 → 48 kHz`, `176.4 → 88.2 → 44.1 kHz`) when a DAC rejects a rate, plus an optional **Max Sample-Rate Cap** (e.g. `96 kHz` for optical/SPDIF DACs that drop lock at `192 kHz`).
- **Broad USB & 32-Bit DAC Compatibility:** Automatically negotiates `24-bit`, `32-bit` (`24-bit` valid or `32-bit` PCM), `32-bit IEEE Float`, and standard `16-bit` PCM containers across USB/XMOS/Thesycon/SPDIF drivers.
- **One-Click Output Device Switching & Hot-Plug:** Switch your Windows default playback device directly from the BitSync tray menu, lock switching to a specific DAC, and react in real time to USB hot-plugging or external Windows Sound Settings format changes.
- **Restore Format on Idle / Exit:** Optionally revert your device to a baseline format (e.g. `24-bit / 48 kHz`) after a 5-second pause grace period, when Apple Music closes, or when exiting BitSync.
- **DPI-Aware Native COM UI Automation + Stale-Badge Guard:** Scans top, bottom, and MiniPlayer Apple Music layouts with per-monitor DPI scaling, verifies track transitions before caching so previous-track badges are never mis-cached, and normalizes SMTC `Artist — Album` metadata.
- **Themed Tray UI & Stream Quality Toast:** Adapts to Windows Dark/Light mode with stream quality pills (`HI-RES`, `LOSSLESS`, `ATMOS`, `CAPPED`, `FALLBACK`), smooth slide+fade animation, hover-to-pause, portable startup path auto-healing, and one-click **Check for Updates**.

---

## 🎛️ Tray Menu Reference

| Menu Item | Description |
| --- | --- |
| **Track / Device** | Live display of the active Apple Music track and current Windows output format. |
| **Auto-Switch Enabled** | Pause or resume automatic format switching (immediately re-syncs active track when re-enabled). |
| **Switch Bit Depth (16/24-bit)** | Toggle whether bit depth changes alongside sample rate (some 24/32-bit DACs prefer fixed bit depth). |
| **Smart Sample-Rate Fallback** | Step down by integer multiples (`192 → 96 → 48 kHz`, `176.4 → 88.2 → 44.1 kHz`) when a DAC rejects the native rate. |
| **Inspect Lossless Badge Flyout** | Briefly invokes Apple Music's Lossless badge when `kHz` isn't exposed directly, then dismisses it without stealing focus. |
| **Show Format Toast** | Toggle the themed on-screen format + stream pill + track toast popup. |
| **Dynamic Tray Icon (Live kHz)** | Show the live sample rate (`44`–`384`) and Hi-Res/Lossless color badge directly in the system tray icon. |
| **Start with Windows** | Add or remove BitSync from `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (auto-updates path if `BitSync.exe` is moved). |
| **Switch Output Device** | Switch the active Windows default playback endpoint directly from the tray. |
| **Target Output Device** | Switch any active Windows default device, or lock switching to a specific DAC/endpoint. |
| **Max Sample-Rate Cap** | Cap output at `192 kHz`, `96 kHz` (Optical/SPDIF safe), `48 kHz`, or leave uncapped (`No Limit`). |
| **Manual Switch** | Quick-switch the default playback device to common formats (`16/44.1` through `24/384 kHz`). |
| **Restore Format on Idle/Exit** | Revert to a chosen baseline format (e.g. `24-bit / 48 kHz`) when paused, when Apple Music closes, or on exit. |
| **Re-detect Current Track** | Clears the current track's cached entry and forces a fresh UIA scan. |
| **Clear Track Cache** | Clears all persisted track format entries. |
| **View Activity Log** | Opens the live log window (also accessible by double-clicking the tray icon) with Copy & Clear buttons. |
| **Check for Updates...** | Checks GitHub Releases for a newer version of `BitSync.exe`. |

---

## 🔧 Troubleshooting

> [!TIP]
> **Optical / TOSLINK DAC goes silent on `192 kHz` tracks?** Set **Max Sample-Rate Cap → 96 kHz (Optical / SPDIF Safe)** so `192 kHz` tracks step down cleanly to `96 kHz` and `176.4 kHz` tracks step down to `88.2 kHz`.

- **Track format isn't detected:** Make sure Apple Music isn't minimized to the system tray (Windows UI Automation cannot read a hidden window's controls) and that **Inspect Lossless Badge Flyout** is enabled in the tray menu.
- **Wrong format cached for a track:** Click **Re-detect Current Track** in the tray menu to clear that track's cache entry and re-scan.
- **DAC doesn't switch to `192 kHz` / `176.4 kHz`:** Keep **Smart Sample-Rate Fallback** enabled so BitSync automatically falls back to `96 kHz` / `88.2 kHz` or `48 kHz` / `44.1 kHz`. Check **View Activity Log** to see the exact Core Audio result.

---

## 📁 Configuration & Cache Files

Settings and cached track formats are stored atomically in:

- `%AppData%\BitSync\settings.json`
- `%AppData%\BitSync\track-cache.json`

*(If upgrading from an older `AppleMusicAudioSwitcher` build, existing files in `%AppData%\AppleMusicAudioSwitcher\` are migrated automatically on first launch.)*

---

<details>
<summary><strong>🛠️ For Developers: Building from Source & Project Structure</strong></summary>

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
├── Assets/
│   ├── BitSync.ico               # Unified Liquid Glass app & tray icon
│   ├── logo.png                  # High-res logo for README
│   ├── screenshot-tray-menu.png  # System tray menu screenshot
│   └── screenshot-toast.png      # Format change toast screenshot
├── Audio/
│   └── CoreAudioInterop.cs       # IMMDeviceEnumerator, IMMNotificationClient, IPolicyConfig switching
├── Media/
│   ├── AppleMusicWatcher.cs      # Windows SMTC session & normalized track watcher
│   └── AppleMusicUiaReader.cs    # DPI-aware native COM UI Automation reader + disk cache
├── Settings/
│   ├── AppSettings.cs            # Atomic JSON config persistence + legacy migration
│   ├── StartupManager.cs         # HKCU Run startup toggle + portable path auto-heal
│   └── UpdateChecker.cs          # GitHub Releases update checker
├── Tray/
│   ├── TrayApplicationContext.cs # System tray menu, device switcher, orchestration, log window
│   ├── TrayIconGenerator.cs      # Cached live kHz Hi-Res / Lossless tray badge renderer
│   ├── FormatToastForm.cs        # DPI-aware themed format + quality pill + track toast
│   └── ThemeManager.cs           # Windows Dark/Light mode palette & custom menu renderer
├── BitSync.Core/                 # Platform-independent models, FormatParser, SampleRateFallback, VersionHelper
├── BitSync.Tests/                # xUnit unit tests
└── build-exe.ps1                 # Single-file publish + Desktop shortcut script
```

</details>

---

## 📄 License

Released under the [MIT License](LICENSE).
