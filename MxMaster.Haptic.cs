namespace AppKeys;

internal sealed partial class MxMaster
{
    private const ushort HapticFeature = 0x19B0;

    /// <summary>
    /// Fire-and-forget haptic pulse. A level (0-100) is written first when given; a waveform of -1 only sets the level.
    /// Does nothing without a connected mouse that has the feature. Function numbers follow Solaar: 2 writes [enable, level], 4 plays.
    /// </summary>
    public void Haptic(int waveform, int? level)
    {
        if (_channel is not { } channel || _haptic == 0) return;
        var (device, feature) = (_device, _haptic);
        _ = Task.Run(async () =>
        {
            if (level is { } l)
                await channel.Request(device, feature, 2, l == 0 ? (byte)0 : (byte)1, (byte)(l == 0 ? 50 : Math.Clamp(l, 1, 100))).ConfigureAwait(false);
            if (waveform is >= 0 and <= MacroTypes.MaxWaveform)
                await channel.Request(device, feature, 4, (byte)waveform).ConfigureAwait(false);
        });
    }
}
