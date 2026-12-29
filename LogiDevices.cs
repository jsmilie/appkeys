using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed record HidInfo(string Path, int Pid, ushort UsagePage, ushort Usage, int InLen, int OutLen, string Product, string Connection)
{
    /// <summary>Vendor collections with a long (20 byte) output report can carry HID++ requests.</summary>
    public bool CanQueryHidpp => UsagePage is 0xFF00 or 0xFF43 && OutLen >= 20 && InLen >= 20;
    public bool IsReceiver => Product.Contains("Receiver", StringComparison.OrdinalIgnoreCase);
}

internal static partial class LogiDevices
{
    [GeneratedRegex(@"VID[_&](?:[0-9A-F]{2})?046D", RegexOptions.IgnoreCase)]
    private static partial Regex VendorPattern();

    [GeneratedRegex(@"PID[_&](?:[0-9A-F]{2})?([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex ProductPattern();

    public static bool IsLogitech(string path) => VendorPattern().IsMatch(path);

    public static int PidOf(string path) =>
        ProductPattern().Match(path) is { Success: true } m ? Convert.ToInt32(m.Groups[1].Value, 16) : 0;

    // The "02" source code in VID&02046D marks Bluetooth LE HID paths; everything else is USB, wired or via a receiver.
    public static string ConnectionOf(string path) =>
        path.Contains("VID&02", StringComparison.OrdinalIgnoreCase) ? "Bluetooth" : "USB or receiver";

    public static string? NameOf(nint device)
    {
        uint size = 0;
        GetRawInputDeviceName(device, RIDI_DEVICENAME, null, ref size);
        if (size == 0) return null;
        var name = new StringBuilder((int)size);
        return GetRawInputDeviceName(device, RIDI_DEVICENAME, name, ref size) == uint.MaxValue ? null : name.ToString();
    }

    public static List<HidInfo> List(Action<string> log)
    {
        var result = new List<HidInfo>();
        uint count = 0;
        var entrySize = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
        GetRawInputDeviceList(null, ref count, entrySize);
        var devices = new RAWINPUTDEVICELIST[count];
        if (count == 0 || GetRawInputDeviceList(devices, ref count, entrySize) == uint.MaxValue)
        {
            log("Could not list input devices.");
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var device in devices.Take((int)count))
        {
            var path = NameOf(device.hDevice);
            if (path is null || !IsLogitech(path) || !seen.Add(path)) continue;
            var info = Describe(path);
            result.Add(info);
            log($"{info.Product} | PID {info.Pid:X4} | {info.Connection} | usage {info.UsagePage:X4}/{info.Usage:X} | in {info.InLen} out {info.OutLen}"
                + (info.CanQueryHidpp ? " | HID++ capable" : ""));
        }
        if (result.Count == 0) log("No Logitech HID devices found.");
        return result;
    }

    /// <summary>HID interfaces of every other vendor, without logging.</summary>
    public static List<HidInfo> ListOthers()
    {
        uint count = 0;
        var entrySize = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
        GetRawInputDeviceList(null, ref count, entrySize);
        var devices = new RAWINPUTDEVICELIST[count];
        if (count == 0 || GetRawInputDeviceList(devices, ref count, entrySize) == uint.MaxValue) return [];
        return [.. devices.Take((int)count).Where(d => d.dwType == RIM_TYPEHID).Select(d => NameOf(d.hDevice)).OfType<string>()
            .Where(path => !IsLogitech(path)).Distinct(StringComparer.OrdinalIgnoreCase).Select(Describe)];
    }

    private static HidInfo Describe(string path)
    {
        ushort page = 0, usage = 0;
        int inLen = 0, outLen = 0;
        var product = "(unknown)";
        // Access 0 lets us read strings and capabilities even from devices Windows keeps exclusive (mice, keyboards).
        using var handle = CreateFile(path, 0, FILE_SHARE_READ_WRITE, 0, OPEN_EXISTING, 0, 0);
        if (!handle.IsInvalid)
        {
            var name = new StringBuilder(128);
            if (HidD_GetProductString(handle, name, 256)) product = name.ToString();
            if (HidD_GetPreparsedData(handle, out var data))
            {
                if (HidP_GetCaps(data, out var caps) == 0x110000)
                    (page, usage, inLen, outLen) = (caps.UsagePage, caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength);
                HidD_FreePreparsedData(data);
            }
        }
        return new HidInfo(path, PidOf(path), page, usage, inLen, outLen, product, ConnectionOf(path));
    }

    public static string Win32Message() => new Win32Exception(Marshal.GetLastWin32Error()).Message;
}
