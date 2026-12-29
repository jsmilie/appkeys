using System.Runtime.InteropServices;

namespace AppKeys;

/// <summary>Mute state of every active recording device, through Core Audio. Teams and other call apps record from a different endpoint than the default one, so all of them are muted together. Every call enumerates again, so plugged or unplugged devices are picked up.</summary>
internal static class MicMute
{
    /// <summary>Raised after AppKeys itself toggled the mute.</summary>
    public static event Action? Toggled;

    public static bool IsMuted() => Read() == true;

    /// <summary>Whether every recording device is muted, or null when there is none.</summary>
    public static bool? Read()
    {
        var volumes = OpenAll();
        try
        {
            var any = false;
            foreach (var volume in volumes)
            {
                if (volume.GetMute(out var muted) != 0) continue;
                if (!muted) return false;
                any = true;
            }
            return any ? true : null;
        }
        finally { Release(volumes); }
    }

    public static void Toggle()
    {
        var volumes = OpenAll();
        try
        {
            var mute = !IsMutedIn(volumes);
            var none = Guid.Empty;
            foreach (var volume in volumes) volume.SetMute(mute, ref none);
        }
        finally { Release(volumes); }
        Toggled?.Invoke();
    }

    private static bool IsMutedIn(List<IAudioEndpointVolume> volumes) =>
        volumes.Count > 0 && volumes.All(v => v.GetMute(out var muted) == 0 && muted);

    private static void Release(List<IAudioEndpointVolume> volumes)
    {
        foreach (var volume in volumes) Marshal.ReleaseComObject(volume);
    }

    private static List<IAudioEndpointVolume> OpenAll()
    {
        var result = new List<IAudioEndpointVolume>();
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            try
            {
                if (enumerator.EnumAudioEndpoints(DataFlowCapture, DeviceStateActive, out var devices) != 0) return result;
                try
                {
                    devices.GetCount(out var count);
                    for (uint i = 0; i < count; i++)
                    {
                        if (devices.Item(i, out var device) != 0) continue;
                        try
                        {
                            var iid = typeof(IAudioEndpointVolume).GUID;
                            if (device.Activate(ref iid, ClsctxAll, 0, out var volume) == 0) result.Add((IAudioEndpointVolume)volume);
                        }
                        finally { Marshal.ReleaseComObject(device); }
                    }
                }
                finally { Marshal.ReleaseComObject(devices); }
            }
            finally { Marshal.ReleaseComObject(enumerator); }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { }
        return result;
    }

    private const int DataFlowCapture = 1;
    internal const int ClsctxAll = 23;
    private const uint DeviceStateActive = 1;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint clsCtx, nint activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    // Methods that are not called keep the vtable order.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(nint notify);
        [PreserveSig] int UnregisterControlChangeNotify(nint notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
