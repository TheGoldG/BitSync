# BitSync for Apple Music (Windows)

Automatically switches your Windows playback device's **sample rate** and **bit depth** to match the currently playing lossless track in **Apple Music for Windows**.

## How It Works

1. **Track Detection (Windows SMTC):** Listens to `GlobalSystemMediaTransportControlsSessionManager` for Apple Music track and playback state changes.
2. **Format Detection (Native COM UI Automation + Disk Cache):** Uses `UIAutomationCore` (`Interop.UIAutomationClient`) with batched `CacheRequest` queries scoped to Apple Music's transport bar to detect lossless, hi-res lossless, Dolby Atmos, and AAC formats. Exact detections are cached to disk (`%AppData%\BitSync\track-cache.json`) for instant repeat switching.
3. **Device Format Switching (Windows Core Audio):** Uses `IMMDeviceEnumerator`, `IMMNotificationClient` (for USB DAC hot-plug / default device changes), and `IPolicyConfig::SetDeviceFormat` with `WAVEFORMATEXTENSIBLE` (including automatic `24-bit` vs `32-bit` container fallback and integer-multiple sample-rate fallback like `192 → 96 → 48 kHz` or `176.4 → 88.2 → 44.1 kHz`).
4. **System Tray UI:** Runs quietly in the Windows notification area with live track/device status, DPI-aware themed format toast popups, manual presets, and an activity log window.

## Requirements

- Windows 10 (build 19041+) or Windows 11
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (to build from source)
- Apple Music for Windows (Microsoft Store) with **Lossless / Hi-Res Lossless** enabled in Settings → Playback

## Build & Run

```powershell
dotnet build BitSync.sln -c Release
dotnet test BitSync.Tests/BitSync.Tests.csproj -c Release
dotnet run --project BitSync.csproj -c Release
```

To publish a standalone single-file `.exe` (no .NET runtime required on target PC) and create a Desktop shortcut:

```powershell
.\build-exe.ps1
```

Or publish manually:

```powershell
dotnet publish BitSync.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist
```

## Tray Menu Options

- **Auto-Switch Enabled:** Pause or resume automatic format switching.
- **Switch Bit Depth (16/24-bit):** Toggle whether bit depth is changed alongside sample rate (some DACs work best left at 24-bit while switching sample rate).
- **Smart Sample-Rate Fallback:** Automatically step down by integer multiples within the same clock family (`192 → 96 → 48 kHz`, `176.4 → 88.2 → 44.1 kHz`) if your DAC doesn't support the track's native rate.
- **Inspect Lossless Badge Flyout:** If Apple Music hides the exact `kHz` behind the clickable Lossless badge, briefly invokes the badge to read the flyout and dismisses it without stealing focus.
- **Show Format Toast:** Toggle the themed on-screen format + track toast when the format changes.
- **Start with Windows:** Toggle automatic startup via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **Target Output Device:** Switch whichever device is the Windows default, or lock switching to a specific DAC/endpoint.
- **Manual Switch:** Quick-switch your default playback device to common formats (`44.1` through `192 kHz`).
- **Restore Format on Idle/Exit:** Optionally revert your device to a baseline format (e.g. `24-bit / 48 kHz`) when Apple Music pauses or BitSync exits.
- **Re-detect Current Track / Clear Track Cache:** Force a fresh UIA scan for the active track or wipe the persisted cache.
- **View Activity Log:** Double-click the tray icon or click this item to inspect, copy, or clear real-time logs.

## License

[MIT](LICENSE)
