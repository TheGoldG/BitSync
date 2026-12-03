using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BitSync.Core;

namespace BitSync.Audio;

internal enum EDataFlow
{
    eRender = 0,
    eCapture = 1,
    eAll = 2
}

internal enum ERole
{
    eConsole = 0,
    eMultimedia = 1,
    eCommunications = 2
}

[StructLayout(LayoutKind.Sequential)]
internal struct PROPERTYKEY
{
    public Guid fmtid;
    public uint pid;
}

[StructLayout(LayoutKind.Explicit)]
internal struct PROPVARIANT
{
    [FieldOffset(0)] public ushort vt;
    [FieldOffset(8)] public IntPtr pwszVal;
    [FieldOffset(8)] public Blob blobVal;

    [StructLayout(LayoutKind.Sequential)]
    public struct Blob
    {
        public uint cbSize;
        public IntPtr pBlobData;
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct WAVEFORMATEX
{
    public ushort wFormatTag;
    public ushort nChannels;
    public uint nSamplesPerSec;
    public uint nAvgBytesPerSec;
    public ushort nBlockAlign;
    public ushort wBitsPerSample;
    public ushort cbSize;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct WAVEFORMATEXTENSIBLE
{
    public WAVEFORMATEX Format;
    public ushort wValidBitsPerSample; // union with wSamplesPerBlock / wReserved
    public uint dwChannelMask;
    public Guid SubFormat;
}

[ComImport]
[Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
internal class MMDeviceEnumeratorComObject
{
}

[ComImport]
[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceCollection
{
    [PreserveSig]
    int GetCount(out uint pcDevices);

    [PreserveSig]
    int Item(uint nDevice, out IMMDevice ppDevice);
}

[ComImport]
[Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMNotificationClient
{
    [PreserveSig]
    int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, uint dwNewState);

    [PreserveSig]
    int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);

    [PreserveSig]
    int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);

    [PreserveSig]
    int OnDefaultDeviceChanged(EDataFlow flow, ERole role, [MarshalAs(UnmanagedType.LPWStr)] string? pwstrDefaultDeviceId);

    [PreserveSig]
    int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, PROPERTYKEY key);
}

[ComImport]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    [PreserveSig]
    int EnumAudioEndpoints(EDataFlow dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);

    [PreserveSig]
    int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);

    [PreserveSig]
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);

    [PreserveSig]
    int RegisterEndpointNotificationCallback(IMMNotificationClient pClient);

    [PreserveSig]
    int UnregisterEndpointNotificationCallback(IMMNotificationClient pClient);
}

[ComImport]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    [PreserveSig]
    int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);

    [PreserveSig]
    int OpenPropertyStore(uint stgmAccess, out IPropertyStore ppProperties);

    [PreserveSig]
    int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);

    [PreserveSig]
    int GetState(out uint pdwState);
}

[ComImport]
[Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore
{
    [PreserveSig]
    int GetCount(out uint cProps);

    [PreserveSig]
    int GetAt(uint iProp, out PROPERTYKEY pkey);

    [PreserveSig]
    int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);

    [PreserveSig]
    int SetValue(ref PROPERTYKEY key, ref PROPVARIANT propvar);

    [PreserveSig]
    int Commit();
}

[ComImport]
[Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
internal class PolicyConfigClientComObject
{
}

[ComImport]
[Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    [PreserveSig]
    int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out IntPtr ppFormat);

    [PreserveSig]
    int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out IntPtr ppFormat);

    [PreserveSig]
    int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);

    [PreserveSig]
    int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr pMixFormat);

    [PreserveSig]
    int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out long pmftDefaultPeriod, out long pmftMinimumPeriod);

    [PreserveSig]
    int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref long pmftPeriod);

    [PreserveSig]
    int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out IntPtr pMode);

    [PreserveSig]
    int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr mode);

    [PreserveSig]
    int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref PROPERTYKEY key, out PROPVARIANT pv);

    [PreserveSig]
    int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref PROPERTYKEY key, ref PROPVARIANT pv);

    [PreserveSig]
    int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ERole role);

    [PreserveSig]
    int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bVisible);
}

/// <summary>
/// Listens for Windows Core Audio endpoint changes (plugging in a USB DAC, switching default
/// playback devices, or external sample-rate/format changes in Windows Sound Settings).
/// </summary>
public sealed class AudioEndpointWatcher : IMMNotificationClient, IDisposable
{
    private static readonly Guid FmtIdAudioEngineDeviceFormat = new("f19f064d-082c-4e27-bc73-6882a1bb8e4c");
    private static readonly Guid FmtIdAudioEngineOemFormat = new("e4870e26-3cc5-4cd2-ba46-ca0a9a70ed04");
    private static readonly Guid FmtIdDeviceFriendlyName = new("a45c254e-df1c-4efd-8020-67d146a850e0");

    private IMMDeviceEnumerator? _enumerator;
    private bool _disposed;

    public event Action<string?>? DefaultPlaybackDeviceChanged;
    public event Action? DevicesChanged;

    public void Start()
    {
        if (_enumerator is not null)
            return;

        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        int hr = enumerator.RegisterEndpointNotificationCallback(this);
        if (hr == 0)
        {
            _enumerator = enumerator;
        }
        else
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    int IMMNotificationClient.OnDeviceStateChanged(string pwstrDeviceId, uint dwNewState)
    {
        DevicesChanged?.Invoke();
        return 0;
    }

    int IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId)
    {
        DevicesChanged?.Invoke();
        return 0;
    }

    int IMMNotificationClient.OnDeviceRemoved(string pwstrDeviceId)
    {
        DevicesChanged?.Invoke();
        return 0;
    }

    int IMMNotificationClient.OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? pwstrDefaultDeviceId)
    {
        if (flow == EDataFlow.eRender && role == ERole.eMultimedia)
        {
            DefaultPlaybackDeviceChanged?.Invoke(pwstrDefaultDeviceId);
        }
        return 0;
    }

    int IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PROPERTYKEY key)
    {
        if (key.fmtid == FmtIdAudioEngineDeviceFormat ||
            key.fmtid == FmtIdAudioEngineOemFormat ||
            (key.fmtid == FmtIdDeviceFriendlyName && key.pid == 14))
        {
            DevicesChanged?.Invoke();
        }
        return 0;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_enumerator is not null)
        {
            try { _enumerator.UnregisterEndpointNotificationCallback(this); } catch { /* ignore */ }
            try { Marshal.ReleaseComObject(_enumerator); } catch { /* ignore */ }
            _enumerator = null;
        }
    }
}

public sealed class AudioDeviceManager
{
    private const ushort WAVE_FORMAT_PCM = 1;
    private const ushort WAVE_FORMAT_IEEE_FLOAT = 3;
    private const ushort WAVE_FORMAT_EXTENSIBLE = 0xFFFE;
    private const uint STGM_READ = 0x00000000;
    private const uint DEVICE_STATE_ACTIVE = 0x00000001;
    private static readonly Guid KSDATAFORMAT_SUBTYPE_PCM = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly Guid KSDATAFORMAT_SUBTYPE_IEEE_FLOAT = new("00000003-0000-0010-8000-00aa00389b71");

    private static readonly PROPERTYKEY PKEY_Device_FriendlyName = new()
    {
        fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
        pid = 14
    };

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PROPVARIANT pvar);

    public AudioDeviceInfo? GetDefaultPlaybackDeviceInfo()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        IMMDevice? device = null;
        try
        {
            int hr = enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out device);
            if (hr != 0 || device is null)
                return null;

            return ReadDeviceInfo(device, isDefault: true);
        }
        finally
        {
            if (device is not null)
                Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    public IReadOnlyList<AudioDeviceInfo> GetActivePlaybackDevices()
    {
        var results = new List<AudioDeviceInfo>();
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        IMMDeviceCollection? collection = null;
        IMMDevice? defaultDevice = null;
        string? defaultId = null;

        try
        {
            if (enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out defaultDevice) == 0 &&
                defaultDevice is not null &&
                defaultDevice.GetId(out string idStr) == 0)
            {
                defaultId = idStr;
            }

            int hr = enumerator.EnumAudioEndpoints(EDataFlow.eRender, DEVICE_STATE_ACTIVE, out collection);
            if (hr != 0 || collection is null)
                return results;

            hr = collection.GetCount(out uint count);
            if (hr != 0)
                return results;

            for (uint i = 0; i < count; i++)
            {
                IMMDevice? device = null;
                try
                {
                    if (collection.Item(i, out device) == 0 && device is not null)
                    {
                        var info = ReadDeviceInfo(device, isDefault: false);
                        if (info is not null)
                        {
                            bool isDef = !string.IsNullOrEmpty(defaultId) &&
                                         string.Equals(info.Id, defaultId, StringComparison.OrdinalIgnoreCase);
                            results.Add(isDef ? info with { IsDefault = true } : info);
                        }
                    }
                }
                finally
                {
                    if (device is not null)
                        Marshal.ReleaseComObject(device);
                }
            }

            return results;
        }
        finally
        {
            if (defaultDevice is not null)
                Marshal.ReleaseComObject(defaultDevice);
            if (collection is not null)
                Marshal.ReleaseComObject(collection);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    public bool SetDefaultPlaybackDevice(string deviceId, string friendlyName, out string message)
    {
        var policyConfig = (IPolicyConfig)new PolicyConfigClientComObject();
        try
        {
            int hrMultimedia = policyConfig.SetDefaultEndpoint(deviceId, ERole.eMultimedia);
            int hrConsole = policyConfig.SetDefaultEndpoint(deviceId, ERole.eConsole);
            _ = policyConfig.SetDefaultEndpoint(deviceId, ERole.eCommunications);

            if (hrMultimedia == 0 || hrConsole == 0)
            {
                message = $"Switched Windows default output device to '{friendlyName}'.";
                return true;
            }

            message = $"Failed to set default output device '{friendlyName}' (HRESULT 0x{hrMultimedia:X8}).";
            return false;
        }
        catch (Exception ex)
        {
            message = $"Failed to set default output device '{friendlyName}': {ex.Message}";
            return false;
        }
        finally
        {
            Marshal.ReleaseComObject(policyConfig);
        }
    }

    public AudioFormat GetDeviceFormat(string deviceId)
    {
        var policyConfig = (IPolicyConfig)new PolicyConfigClientComObject();
        IntPtr pFormat = IntPtr.Zero;
        try
        {
            int hr = policyConfig.GetDeviceFormat(deviceId, 0, out pFormat);
            if (hr != 0 || pFormat == IntPtr.Zero)
                return new AudioFormat(0, 0, 0);

            WAVEFORMATEX wfx = Marshal.PtrToStructure<WAVEFORMATEX>(pFormat);
            int bitDepth = wfx.wBitsPerSample;

            if (wfx.wFormatTag == WAVE_FORMAT_EXTENSIBLE && wfx.cbSize >= 22)
            {
                WAVEFORMATEXTENSIBLE wfxe = Marshal.PtrToStructure<WAVEFORMATEXTENSIBLE>(pFormat);
                if (wfxe.wValidBitsPerSample > 0)
                    bitDepth = wfxe.wValidBitsPerSample;
            }

            return new AudioFormat(bitDepth, (int)wfx.nSamplesPerSec, wfx.nChannels);
        }
        finally
        {
            if (pFormat != IntPtr.Zero)
                Marshal.FreeCoTaskMem(pFormat);
            Marshal.ReleaseComObject(policyConfig);
        }
    }

    public SwitchResult SetDefaultDeviceFormat(
        int sampleRate,
        int bitDepth,
        bool switchBitDepth,
        string? allowedDeviceId = null,
        bool enableSampleRateFallback = true,
        int maxSampleRate = 0)
    {
        var deviceInfo = GetDefaultPlaybackDeviceInfo();
        if (deviceInfo is null)
        {
            return new SwitchResult(SwitchOutcome.Failed, null, "None", "No default playback device found.");
        }

        if (!string.IsNullOrEmpty(allowedDeviceId) &&
            !string.Equals(deviceInfo.Id, allowedDeviceId, StringComparison.OrdinalIgnoreCase))
        {
            return new SwitchResult(
                SwitchOutcome.SkippedDeviceNotAllowed,
                deviceInfo.CurrentFormat,
                deviceInfo.FriendlyName,
                $"Skipped switching '{deviceInfo.FriendlyName}' (target device filter active).");
        }

        int targetBitDepth = switchBitDepth
            ? bitDepth
            : (deviceInfo.CurrentFormat.BitDepth > 0 ? deviceInfo.CurrentFormat.BitDepth : bitDepth);

        bool wasCapped = maxSampleRate > 0 && sampleRate > maxSampleRate;
        var candidateRates = SampleRateFallback.GetFallbackChain(sampleRate, enableSampleRateFallback, maxSampleRate);
        int topAllowedRate = candidateRates[0];

        var policyConfig = (IPolicyConfig)new PolicyConfigClientComObject();
        IntPtr pCurrent = IntPtr.Zero;

        try
        {
            int hr = policyConfig.GetDeviceFormat(deviceInfo.Id, 0, out pCurrent);
            if (hr != 0 || pCurrent == IntPtr.Zero)
            {
                return new SwitchResult(
                    SwitchOutcome.Failed,
                    deviceInfo.CurrentFormat,
                    deviceInfo.FriendlyName,
                    $"GetDeviceFormat failed (HRESULT 0x{hr:X8}).");
            }

            WAVEFORMATEX baseWfx = Marshal.PtrToStructure<WAVEFORMATEX>(pCurrent);
            ushort channels = baseWfx.nChannels > 0 ? baseWfx.nChannels : (ushort)2;
            uint channelMask = 0x3; // KSAUDIO_SPEAKER_STEREO

            if (baseWfx.wFormatTag == WAVE_FORMAT_EXTENSIBLE && baseWfx.cbSize >= 22)
            {
                var currentExt = Marshal.PtrToStructure<WAVEFORMATEXTENSIBLE>(pCurrent);
                if (currentExt.dwChannelMask != 0)
                    channelMask = currentExt.dwChannelMask;
            }

            int lastHr = 0;

            foreach (int candidateRate in candidateRates)
            {
                bool isDriverFallback = candidateRate < topAllowedRate;

                if (deviceInfo.CurrentFormat.SampleRate == candidateRate &&
                    deviceInfo.CurrentFormat.BitDepth == targetBitDepth)
                {
                    string alreadyMsg = DescribeOutcome(
                        prefix: "Already at",
                        deviceName: null,
                        format: deviceInfo.CurrentFormat,
                        requestedRate: sampleRate,
                        wasCapped: wasCapped,
                        isDriverFallback: isDriverFallback);

                    return new SwitchResult(
                        SwitchOutcome.AlreadyAtFormat,
                        deviceInfo.CurrentFormat,
                        deviceInfo.FriendlyName,
                        alreadyMsg,
                        WasFallback: isDriverFallback,
                        WasCapped: wasCapped);
                }

                lastHr = TryApplyFormatVariants(policyConfig, deviceInfo.Id, channels, channelMask, (uint)candidateRate, (ushort)targetBitDepth);
                if (lastHr == 0)
                {
                    var updated = GetDeviceFormat(deviceInfo.Id);
                    string switchedMsg = DescribeOutcome(
                        prefix: "Switched",
                        deviceName: deviceInfo.FriendlyName,
                        format: updated,
                        requestedRate: sampleRate,
                        wasCapped: wasCapped,
                        isDriverFallback: isDriverFallback);

                    return new SwitchResult(
                        SwitchOutcome.Switched,
                        updated,
                        deviceInfo.FriendlyName,
                        switchedMsg,
                        WasFallback: isDriverFallback,
                        WasCapped: wasCapped);
                }
            }

            return new SwitchResult(
                SwitchOutcome.Failed,
                deviceInfo.CurrentFormat,
                deviceInfo.FriendlyName,
                $"SetDeviceFormat failed for {targetBitDepth}-bit/{sampleRate} Hz (HRESULT 0x{lastHr:X8}).");
        }
        finally
        {
            if (pCurrent != IntPtr.Zero)
                Marshal.FreeCoTaskMem(pCurrent);
            Marshal.ReleaseComObject(policyConfig);
        }
    }

    private static string DescribeOutcome(
        string prefix,
        string? deviceName,
        AudioFormat format,
        int requestedRate,
        bool wasCapped,
        bool isDriverFallback)
    {
        string target = deviceName is null ? $"{format}" : $"{deviceName} to {format}";
        if (isDriverFallback)
        {
            return $"{prefix} {target} (DAC fallback from {requestedRate / 1000.0:0.##} kHz).";
        }
        if (wasCapped)
        {
            return $"{prefix} {target} (capped from {requestedRate / 1000.0:0.##} kHz).";
        }
        return $"{prefix} {target}.";
    }

    private AudioDeviceInfo? ReadDeviceInfo(IMMDevice device, bool isDefault)
    {
        int hr = device.GetId(out string deviceId);
        if (hr != 0 || string.IsNullOrEmpty(deviceId))
            return null;

        string friendlyName = GetFriendlyName(device) ?? "Default Playback Device";
        AudioFormat currentFormat = GetDeviceFormat(deviceId);
        return new AudioDeviceInfo(deviceId, friendlyName, currentFormat, isDefault);
    }

    private static int TryApplyFormatVariants(
        IPolicyConfig policyConfig,
        string deviceId,
        ushort channels,
        uint channelMask,
        uint sampleRate,
        ushort targetBitDepth)
    {
        if (targetBitDepth == 32)
        {
            int hr32 = ApplyExtensibleFormat(policyConfig, deviceId, channels, channelMask, sampleRate, 32, 32, KSDATAFORMAT_SUBTYPE_PCM);
            if (hr32 != 0)
                hr32 = ApplyExtensibleFormat(policyConfig, deviceId, channels, channelMask, sampleRate, 32, 32, KSDATAFORMAT_SUBTYPE_IEEE_FLOAT);
            if (hr32 != 0)
                hr32 = ApplyExtensibleFormat(policyConfig, deviceId, channels, channelMask, sampleRate, 32, 24, KSDATAFORMAT_SUBTYPE_PCM);
            if (hr32 != 0)
                hr32 = ApplySimpleFormat(policyConfig, deviceId, WAVE_FORMAT_IEEE_FLOAT, channels, sampleRate, 32);
            return hr32;
        }

        // 1. Exact container size matching targetBitDepth (e.g. 16/16 or 24/24).
        int hr = ApplyExtensibleFormat(policyConfig, deviceId, channels, channelMask, sampleRate, targetBitDepth, targetBitDepth, KSDATAFORMAT_SUBTYPE_PCM);

        if (targetBitDepth == 24)
        {
            // 2. Many USB DAC drivers (XMOS/Thesycon/UAC2) require a 32-bit container for 24-bit valid samples.
            if (hr != 0)
                hr = ApplyExtensibleFormat(policyConfig, deviceId, channels, channelMask, sampleRate, 32, 24, KSDATAFORMAT_SUBTYPE_PCM);

            // 3. Fallback for 32-bit-only DAC drivers (32-bit PCM or 32-bit IEEE Float).
            if (hr != 0)
                hr = ApplyExtensibleFormat(policyConfig, deviceId, channels, channelMask, sampleRate, 32, 32, KSDATAFORMAT_SUBTYPE_PCM);
            if (hr != 0)
                hr = ApplyExtensibleFormat(policyConfig, deviceId, channels, channelMask, sampleRate, 32, 32, KSDATAFORMAT_SUBTYPE_IEEE_FLOAT);
        }
        else if (targetBitDepth == 16 && hr != 0)
        {
            // Fallback: standard WAVE_FORMAT_PCM for 16-bit.
            hr = ApplySimpleFormat(policyConfig, deviceId, WAVE_FORMAT_PCM, channels, sampleRate, 16);
        }

        return hr;
    }

    private static int ApplyExtensibleFormat(
        IPolicyConfig policyConfig,
        string deviceId,
        ushort channels,
        uint channelMask,
        uint sampleRate,
        ushort containerBits,
        ushort validBits,
        Guid subFormat)
    {
        ushort blockAlign = (ushort)(channels * (containerBits / 8));
        var wfxe = new WAVEFORMATEXTENSIBLE
        {
            Format = new WAVEFORMATEX
            {
                wFormatTag = WAVE_FORMAT_EXTENSIBLE,
                nChannels = channels,
                nSamplesPerSec = sampleRate,
                nAvgBytesPerSec = sampleRate * blockAlign,
                nBlockAlign = blockAlign,
                wBitsPerSample = containerBits,
                cbSize = 22
            },
            wValidBitsPerSample = validBits,
            dwChannelMask = channelMask,
            SubFormat = subFormat
        };

        IntPtr ptr = Marshal.AllocCoTaskMem(Marshal.SizeOf<WAVEFORMATEXTENSIBLE>());
        try
        {
            Marshal.StructureToPtr(wfxe, ptr, false);
            return policyConfig.SetDeviceFormat(deviceId, ptr, IntPtr.Zero);
        }
        finally
        {
            Marshal.FreeCoTaskMem(ptr);
        }
    }

    private static int ApplySimpleFormat(
        IPolicyConfig policyConfig,
        string deviceId,
        ushort formatTag,
        ushort channels,
        uint sampleRate,
        ushort bitsPerSample)
    {
        ushort blockAlign = (ushort)(channels * (bitsPerSample / 8));
        var wfx = new WAVEFORMATEX
        {
            wFormatTag = formatTag,
            nChannels = channels,
            nSamplesPerSec = sampleRate,
            nAvgBytesPerSec = sampleRate * blockAlign,
            nBlockAlign = blockAlign,
            wBitsPerSample = bitsPerSample,
            cbSize = 0
        };

        IntPtr ptr = Marshal.AllocCoTaskMem(Marshal.SizeOf<WAVEFORMATEX>());
        try
        {
            Marshal.StructureToPtr(wfx, ptr, false);
            return policyConfig.SetDeviceFormat(deviceId, ptr, IntPtr.Zero);
        }
        finally
        {
            Marshal.FreeCoTaskMem(ptr);
        }
    }

    private static string? GetFriendlyName(IMMDevice device)
    {
        int hr = device.OpenPropertyStore(STGM_READ, out IPropertyStore store);
        if (hr != 0 || store is null)
            return null;

        PROPVARIANT pv = default;
        try
        {
            PROPERTYKEY key = PKEY_Device_FriendlyName;
            hr = store.GetValue(ref key, out pv);
            if (hr == 0 && pv.vt == 31 && pv.pwszVal != IntPtr.Zero) // VT_LPWSTR = 31
            {
                return Marshal.PtrToStringUni(pv.pwszVal);
            }
            return null;
        }
        finally
        {
            PropVariantClear(ref pv);
            Marshal.ReleaseComObject(store);
        }
    }
}
