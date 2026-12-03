# Apple Music Audio Switcher (Windows)

Automatically switches your Windows default playback device's **sample rate** and **bit depth** to match the currently playing lossless track in **Apple Music for Windows**.

## How It Works

1. **Track Detection (Windows SMTC):** Listens to `GlobalSystemMediaTransportControlsSessionManager` for Apple Music track and playback state changes.
2. **Format Detection (UI Automation + Cache):** Scans the Apple Music window via Windows UI Automation for the active track's lossless format (e.g., `24-bit/192 kHz`, `16-bit/44.1 kHz`) and caches matched tracks in memory so repeat plays switch immediately.
3. **Device Format Switching (Windows Core Audio):** Uses `IMMDeviceEnumerator` and `IPolicyConfig::SetDeviceFormat` with `WAVEFORMATEXTENSIBLE` (with automatic `24-bit` vs `32-bit` container fallback for USB DAC drivers) to update your default playback device.
4. **System Tray UI:** Runs quietly in the Windows notification area with live track/device status, toggles, and an activity log window.

## Requirements

- Windows 10 (build 19041+) or Windows 11
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (to build from source)
- Apple Music for Windows (Microsoft Store) with **Lossless / Hi-Res Lossless** enabled in Settings → Playback

## Build & Run

```powershell
cd AppleMusicAudioSwitcher
dotnet build -c Release
dotnet run -c Release
```

To publish a standalone single-file `.exe` (no .NET runtime required on target PC):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Tray Menu Options

- **Auto-Switch Enabled:** Pause or resume automatic format switching.
- **Switch Bit Depth (16/24-bit):** Toggle whether bit depth is changed alongside sample rate (some DACs work best left at 24-bit while switching sample rate).
- **Inspect Lossless Badge Flyout:** If Apple Music hides the exact `kHz` behind the clickable Lossless badge on your version, enabling this briefly invokes the badge to read the flyout and dismisses it.
- **Show Tray Notifications:** Toggle balloon notifications when the format changes.
- **View Activity Log:** Double-click the tray icon or click this item to inspect real-time track detection and Core Audio switching logs.
