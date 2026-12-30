using System.Text;

namespace AppKeys;

/// <summary>
/// Battery of Logitech mice over HID++ 2.0: UnifiedBattery (0x1004) getStatus, falling back to BatteryStatus (0x1000).
/// Both put the percentage in byte 4 and the charging state in byte 6. Each read opens short-lived channels of its own.
/// </summary>
internal static class BatteryHidpp
{
    private const ushort UnifiedBattery = 0x1004, BatteryStatus = 0x1000, DeviceName = 0x0005;
    private const int MaxName = 40;

    // HID++ device types: 3 mouse, 4 touchpad, 5 trackball.
    private static bool IsMouse(int type) => type is 3 or 4 or 5;

    public static async Task<List<BatteryInfo>> Read()
    {
        var result = new List<BatteryInfo>();
        foreach (var info in LogiDevices.List(_ => { }).Where(d => d.CanQueryHidpp))
        {
            using var channel = HidppChannel.Open(info);
            if (channel is null) continue;
            // A receiver hosts up to six devices at indexes 1-6; a direct (wired or Bluetooth) device answers on 0xFF.
            byte[] indexes = info.IsReceiver ? [1, 2, 3, 4, 5, 6] : [0xFF, 0x00];
            foreach (var index in indexes)
            {
                if (await ReadDevice(channel, info, index).ConfigureAwait(false) is not { } battery) continue;
                result.Add(battery);
                if (!info.IsReceiver) break;
            }
        }
        return result;
    }

    private static async Task<BatteryInfo?> ReadDevice(HidppChannel channel, HidInfo info, byte device)
    {
        var (feature, function) = await MxMaster.FeatureIndex(channel, device, UnifiedBattery).ConfigureAwait(false) is { } unified
            ? (unified, 1)
            : (await MxMaster.FeatureIndex(channel, device, BatteryStatus).ConfigureAwait(false) ?? 0, 0);
        if (feature == 0) return null;

        var name = await NameOf(channel, device).ConfigureAwait(false);
        if (name is { } n && !IsMouse(n.Type)) return null;
        if (name is null && info.IsReceiver) return null;

        var report = await channel.Request(device, feature, function).ConfigureAwait(false);
        if (report is null) return null;
        // Level-only devices report 0% plus a bitmask of critical, low, good and full.
        var percent = report[4] > 0 ? report[4] : report[5] switch { 1 => 5, 2 => 20, 4 => 50, 8 => 100, _ => -1 };
        if (percent is < 0 or > 100) return null;
        var text = name?.Text is { Length: > 0 } t ? t : info.Product;
        return new BatteryInfo($"{info.Path}#{device}", text, percent, report[6] is 1 or 2 or 3 or 4);
    }

    internal static async Task<(int Type, string Text)?> NameOf(HidppChannel channel, byte device)
    {
        if (await MxMaster.FeatureIndex(channel, device, DeviceName).ConfigureAwait(false) is not { } feature) return null;
        var count = (int)((await channel.Request(device, feature, 0).ConfigureAwait(false))?[4] ?? 0);
        var type = (await channel.Request(device, feature, 2).ConfigureAwait(false))?[4] ?? -1;
        var name = new StringBuilder();
        while (name.Length < Math.Min(count, MaxName))
        {
            var chunk = await channel.Request(device, feature, 1, (byte)name.Length).ConfigureAwait(false);
            if (chunk is null) break;
            var before = name.Length;
            for (var i = 4; i < chunk.Length && name.Length < count && chunk[i] != 0; i++) name.Append((char)chunk[i]);
            if (name.Length == before) break;
        }
        return (type, name.ToString());
    }
}
