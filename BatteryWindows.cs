using System.Text;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>
/// Battery of Bluetooth mice that Windows reports itself (the device battery property on the HID node). Only mouse-class devices
/// with a Bluetooth ancestor are listed. Logitech mice are skipped here because HID++ reads them (see BatteryHidpp).
/// </summary>
internal static class BatteryWindows
{
    private static readonly Guid MouseClass = new("4d36e96f-e325-11ce-bfc1-08002be10318");
    private static readonly DEVPROPKEY BatteryLevel = new() { Fmtid = new("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), Pid = 2 };
    private static readonly DEVPROPKEY BusDescription = new() { Fmtid = new("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), Pid = 4 };
    private static readonly DEVPROPKEY FriendlyName = new() { Fmtid = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
    private const int MaxDepth = 5;

    public static List<BatteryInfo> Read()
    {
        var result = new List<BatteryInfo>();
        var classGuid = MouseClass;
        var set = SetupDiGetClassDevs(ref classGuid, null, 0, DIGCF_PRESENT);
        if (set == -1) return result;
        try
        {
            var data = new SP_DEVINFO_DATA { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<SP_DEVINFO_DATA>() };
            var seen = new HashSet<string>();
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
                if (Describe(data.DevInst) is { } info && seen.Add(info.Id)) result.Add(info);
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return result;
    }

    private static BatteryInfo? Describe(uint node)
    {
        int? percent = null;
        string? name = null, bluetoothId = null, bluetoothName = null;
        for (var depth = 0; depth < MaxDepth && node != 0; depth++)
        {
            var id = DeviceId(node);
            if (id.Contains("046D", StringComparison.OrdinalIgnoreCase)) return null;
            if (id.StartsWith("BTH", StringComparison.OrdinalIgnoreCase)) (bluetoothId, bluetoothName) = (id, Text(node, FriendlyName));
            percent ??= Percent(node);
            name ??= Text(node, BusDescription);
            if (CM_Get_Parent(out var parent, node, 0) != CR_SUCCESS) break;
            node = parent;
        }
        if (bluetoothId is null || percent is not { } level) return null;
        return new BatteryInfo(bluetoothId, name ?? bluetoothName ?? "Bluetooth mouse", level, false);
    }

    private static string DeviceId(uint node)
    {
        var id = new StringBuilder(260);
        return CM_Get_Device_ID(node, id, (uint)id.Capacity, 0) == CR_SUCCESS ? id.ToString() : "";
    }

    private static int? Percent(uint node)
    {
        var key = BatteryLevel;
        uint size = 1;
        var buffer = new byte[1];
        if (CM_Get_DevNode_Property(node, ref key, out _, buffer, ref size, 0) != CR_SUCCESS || size == 0) return null;
        return buffer[0] <= 100 ? buffer[0] : null;
    }

    private static string? Text(uint node, DEVPROPKEY key)
    {
        uint size = 0;
        CM_Get_DevNode_Property(node, ref key, out _, null, ref size, 0);
        if (size < 4) return null;
        var buffer = new byte[size];
        if (CM_Get_DevNode_Property(node, ref key, out _, buffer, ref size, 0) != CR_SUCCESS) return null;
        var text = Encoding.Unicode.GetString(buffer).TrimEnd('\0').Trim();
        return text.Length == 0 ? null : text;
    }
}
