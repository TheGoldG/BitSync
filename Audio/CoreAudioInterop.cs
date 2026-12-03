using System;
using System.Runtime.InteropServices;

namespace AppleMusicAudioSwitcher.Audio;

public readonly record struct AudioFormat(int BitDepth, int SampleRate, int Channels)
{
    public override string ToString() => $"{BitDepth}-bit / {SampleRate / 1000.0:0.##} kHz";
}

public sealed record AudioDeviceInfo(string Id, string FriendlyName, AudioFormat CurrentFormat);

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
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    [PreserveSig]
    int EnumAudioEndpoints(EDataFlow dataFlow, uint dwStateMask, out IntPtr ppDevices);

    [PreserveSig]
    int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);

    [PreserveSig]
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);

    [PreserveSig]
    int RegisterEndpointNotificationCallback(IntPtr pClient);

    [PreserveSig]
    int UnregisterEndpointNotificationCallback(IntPtr pClient);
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

public sealed class AudioDeviceManager
{
    private const ushort WAVE_FORMAT_PCM = 1;
    private const ushort WAVE_FORMAT_EXTENSIBLE = 0xFFFE;
    private const uint STGM_READ = 0x00000000;
    private static readonly Guid KSDATAFORMAT_SUBTYPE_PCM = new("00000001-0000-0010-8000-00aa00389b71");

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
        int hr = enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out IMMDevice device);
        if (hr != 0 || device is null)
            return null;

        try
        {
            hr = device.GetId(out string deviceId);
            if (hr != 0 || string.IsNullOrEmpty(deviceId))
                return null;

            string friendlyName = GetFriendlyName(device) ?? "Default Playback Device";
            AudioFormat currentFormat = GetDeviceFormat(deviceId);
            return new AudioDeviceInfo(deviceId, friendlyName, currentFormat);
        }
        finally
        {
            Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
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

    public bool TrySetDefaultDeviceFormat(int sampleRate, int bitDepth, bool switchBitDepth, out string message)
    {
        var deviceInfo = GetDefaultPlaybackDeviceInfo();
        if (deviceInfo is null)
        {
            message = "No default playback device found.";
            return false;
        }

        int targetBitDepth = switchBitDepth ? bitDepth : (deviceInfo.CurrentFormat.BitDepth > 0 ? deviceInfo.CurrentFormat.BitDepth : bitDepth);

        if (deviceInfo.CurrentFormat.SampleRate == sampleRate &&
            deviceInfo.CurrentFormat.BitDepth == targetBitDepth)
        {
            message = $"Already at {deviceInfo.CurrentFormat}.";
            return true;
        }

        var policyConfig = (IPolicyConfig)new PolicyConfigClientComObject();
        IntPtr pCurrent = IntPtr.Zero;

        try
        {
            int hr = policyConfig.GetDeviceFormat(deviceInfo.Id, 0, out pCurrent);
            if (hr != 0 || pCurrent == IntPtr.Zero)
            {
                message = $"GetDeviceFormat failed (HRESULT 0x{hr:X8}).";
                return false;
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

            // First attempt: exact container size matching targetBitDepth (e.g. 16/16 or 24/24).
            hr = ApplyExtensibleFormat(policyConfig, deviceInfo.Id, channels, channelMask, (uint)sampleRate, (ushort)targetBitDepth, (ushort)targetBitDepth);

            // Some USB DAC drivers require a 32-bit container for 24-bit valid samples.
            if (hr != 0 && targetBitDepth == 24)
            {
                hr = ApplyExtensibleFormat(policyConfig, deviceInfo.Id, channels, channelMask, (uint)sampleRate, 32, 24);
            }

            // Fallback: try standard WAVE_FORMAT_PCM for 16-bit.
            if (hr != 0 && targetBitDepth == 16)
            {
                hr = ApplyPcmFormat(policyConfig, deviceInfo.Id, channels, (uint)sampleRate, 16);
            }

            if (hr == 0)
            {
                var updated = GetDeviceFormat(deviceInfo.Id);
                message = $"Switched {deviceInfo.FriendlyName} to {updated}.";
                return true;
            }

            message = $"SetDeviceFormat failed for {targetBitDepth}-bit/{sampleRate} Hz (HRESULT 0x{hr:X8}).";
            return false;
        }
        finally
        {
            if (pCurrent != IntPtr.Zero)
                Marshal.FreeCoTaskMem(pCurrent);
            Marshal.ReleaseComObject(policyConfig);
        }
    }

    private static int ApplyExtensibleFormat(
        IPolicyConfig policyConfig,
        string deviceId,
        ushort channels,
        uint channelMask,
        uint sampleRate,
        ushort containerBits,
        ushort validBits)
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
            SubFormat = KSDATAFORMAT_SUBTYPE_PCM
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

    private static int ApplyPcmFormat(
        IPolicyConfig policyConfig,
        string deviceId,
        ushort channels,
        uint sampleRate,
        ushort bitsPerSample)
    {
        ushort blockAlign = (ushort)(channels * (bitsPerSample / 8));
        var wfx = new WAVEFORMATEX
        {
            wFormatTag = WAVE_FORMAT_PCM,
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
