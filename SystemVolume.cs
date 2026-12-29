using System.Runtime.InteropServices;

namespace AppKeys;

internal sealed record VolumeLevel(int Percent, bool Muted);

/// <summary>Volume of the default playback device, the one the volume keys change.</summary>
internal static class SystemVolume
{
    private const int DataFlowRender = 0, RoleMultimedia = 1;

    /// <summary>Null when there is no playback device.</summary>
    public static VolumeLevel? Read()
    {
        MicMute.IMMDevice? device = null;
        object? opened = null;
        var enumerator = (MicMute.IMMDeviceEnumerator)new MicMute.MMDeviceEnumerator();
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(DataFlowRender, RoleMultimedia, out device) != 0) return null;
            var iid = typeof(MicMute.IAudioEndpointVolume).GUID;
            if (device.Activate(ref iid, MicMute.ClsctxAll, 0, out opened) != 0) return null;
            var volume = (MicMute.IAudioEndpointVolume)opened;
            if (volume.GetMasterVolumeLevelScalar(out var level) != 0 || volume.GetMute(out var muted) != 0) return null;
            return new VolumeLevel((int)Math.Round(level * 100), muted);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { return null; }
        finally
        {
            if (opened is not null) Marshal.ReleaseComObject(opened);
            if (device is not null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }
}
