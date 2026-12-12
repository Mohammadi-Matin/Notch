using System;
using System.Runtime.InteropServices;

namespace SLIDE.Services;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
internal class MMDeviceEnumeratorCom { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioEndpointVolume
{
    int RegisterControlChangeNotify(IntPtr notify);
    int UnregisterControlChangeNotify(IntPtr notify);
    int GetChannelCount(out uint count);
    int SetMasterVolumeLevel(float level, ref Guid context);
    int SetMasterVolumeLevelScalar(float level, ref Guid context);
    int GetMasterVolumeLevel(out float level);
    int GetMasterVolumeLevelScalar(out float level);
    int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
    int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
    int GetChannelVolumeLevel(uint channel, out float level);
    int GetChannelVolumeLevelScalar(uint channel, out float level);
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
    int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}

/// <summary>Master volume / mute of the default playback device (Core Audio).</summary>
public sealed class AudioService
{
    private static IAudioEndpointVolume? Endpoint()
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            enumerator.GetDefaultAudioEndpoint(0 /*render*/, 1 /*multimedia*/, out var device);
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 1 /*CLSCTX_INPROC_SERVER*/, IntPtr.Zero, out object o);
            return (IAudioEndpointVolume)o;
        }
        catch { return null; }
    }

    public float? GetVolume()
    {
        try { var e = Endpoint(); if (e == null) return null; e.GetMasterVolumeLevelScalar(out float v); return v; }
        catch { return null; }
    }

    public void SetVolume(float v)
    {
        try { var e = Endpoint(); var g = Guid.Empty; e?.SetMasterVolumeLevelScalar(Math.Clamp(v, 0f, 1f), ref g); } catch { }
    }

    public bool GetMute()
    {
        try { var e = Endpoint(); if (e == null) return false; e.GetMute(out bool m); return m; } catch { return false; }
    }

    public void SetMute(bool mute)
    {
        try { var e = Endpoint(); var g = Guid.Empty; e?.SetMute(mute, ref g); } catch { }
    }
}
