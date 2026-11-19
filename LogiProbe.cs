using System.Buffers.Binary;
using System.Runtime.InteropServices;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>Read-only Logitech probe: lists devices, logs raw input from them and queries HID++ controls. Never diverts or changes a device.</summary>
internal sealed class LogiProbe(nint hwnd, Action<string> emit) : IDisposable
{
    private static readonly string[] MouseButtons =
        ["Left down", "Left up", "Right down", "Right up", "Middle down", "Middle up", "Button4 down", "Button4 up", "Button5 down", "Button5 up", "Wheel", "HWheel"];

    private readonly Dictionary<nint, string> _labels = [];
    private CancellationTokenSource? _cts;

    public bool Running => _cts is not null;

    public void Start()
    {
        if (Running) return;
        _cts = new CancellationTokenSource();
        _labels.Clear();
        if (!Register(RIDEV_INPUTSINK | RIDEV_PAGEONLY, hwnd))
        {
            emit($"Could not start Raw Input: {LogiDevices.Win32Message()}");
            _cts = null;
            return;
        }
        emit("Probe started. Devices:");
        var devices = LogiDevices.List(emit);
        emit("Press buttons on your devices; reports appear below. Querying HID++ controls...");
        var token = _cts.Token;
        _ = Task.Run(async () =>
        {
            foreach (var info in devices.Where(d => d.CanQueryHidpp))
            {
                if (token.IsCancellationRequested) return;
                try { await HidppProbe.QueryAsync(info, emit, token); }
                catch (Exception ex) { emit($"  HID++ query failed for PID {info.Pid:X4}: {ex.Message}"); }
            }
            if (!token.IsCancellationRequested) emit("HID++ query finished.");
        }, token);
    }

    public void Stop()
    {
        if (_cts is null) return;
        _cts.Cancel();
        _cts.Dispose();
        _cts = null;
        Register(RIDEV_REMOVE, 0);
        emit("Probe stopped.");
    }

    public void Dispose() => Stop();

    // Mouse and keyboard report whole-device input; the vendor pages carry HID++ and G-key reports.
    private static bool Register(uint flags, nint target)
    {
        ushort[] pages = [0x0001, 0x000C, 0xFF00, 0xFF43];
        var devices = pages.Select(p => new RAWINPUTDEVICE { usUsagePage = p, usUsage = 0, dwFlags = flags, hwndTarget = target }).ToArray();
        return RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public void OnRawInput(nint lParam)
    {
        if (!Running) return;
        uint size = 0;
        var header = (uint)(8 + 2 * IntPtr.Size);
        GetRawInputData(lParam, RID_INPUT, null, ref size, header);
        if (size <= header) return;
        var buffer = new byte[size];
        if (GetRawInputData(lParam, RID_INPUT, buffer, ref size, header) == uint.MaxValue) return;

        var type = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        var device = (nint)BitConverter.ToInt64(buffer, 8);
        var label = LabelOf(device);
        if (label is null) return;
        var data = buffer.AsSpan((int)header);
        var line = type switch
        {
            RIM_TYPEMOUSE => MouseLine(data),
            RIM_TYPEKEYBOARD => KeyboardLine(data),
            RIM_TYPEHID => HidLine(data),
            _ => null,
        };
        if (line is not null) emit($"{label}: {line}");
    }

    private string? LabelOf(nint device)
    {
        if (_labels.TryGetValue(device, out var cached)) return cached.Length == 0 ? null : cached;
        var path = LogiDevices.NameOf(device);
        var label = path is not null && LogiDevices.IsLogitech(path) ? DeviceLabel(device, path) : "";
        _labels[device] = label;
        return label.Length == 0 ? null : label;
    }

    private static string DeviceLabel(nint device, string path)
    {
        uint size = 0;
        GetRawInputDeviceBytes(device, RIDI_DEVICEINFO, null, ref size);
        var info = new byte[Math.Max(size, 32)];
        var usage = "";
        if (GetRawInputDeviceBytes(device, RIDI_DEVICEINFO, info, ref size) != uint.MaxValue && BinaryPrimitives.ReadUInt32LittleEndian(info.AsSpan(4)) == RIM_TYPEHID)
            usage = $" {BinaryPrimitives.ReadUInt16LittleEndian(info.AsSpan(20)):X4}/{BinaryPrimitives.ReadUInt16LittleEndian(info.AsSpan(22)):X}";
        return $"[PID {LogiDevices.PidOf(path):X4}{usage}]";
    }

    // Movement is skipped on purpose: only button and wheel changes are interesting.
    private static string? MouseLine(ReadOnlySpan<byte> d)
    {
        var flags = BinaryPrimitives.ReadUInt16LittleEndian(d[4..]);
        if (flags == 0) return null;
        var names = MouseButtons.Where((_, bit) => (flags & 1 << bit) != 0);
        var wheel = (flags & 0x0C00) != 0 ? $" ({(short)BinaryPrimitives.ReadUInt16LittleEndian(d[6..])})" : "";
        return $"mouse {string.Join(", ", names)}{wheel}";
    }

    private static string KeyboardLine(ReadOnlySpan<byte> d)
    {
        var make = BinaryPrimitives.ReadUInt16LittleEndian(d);
        var flags = BinaryPrimitives.ReadUInt16LittleEndian(d[2..]);
        var vk = BinaryPrimitives.ReadUInt16LittleEndian(d[6..]);
        return $"key {((flags & 1) != 0 ? "up" : "down")} scan 0x{make:X2} vk 0x{vk:X2}{((flags & 2) != 0 ? " E0" : "")}";
    }

    private static string? HidLine(ReadOnlySpan<byte> d)
    {
        var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(d);
        var count = (int)BinaryPrimitives.ReadUInt32LittleEndian(d[4..]);
        if (length <= 0 || count <= 0 || d.Length < 8 + length) return null;
        var report = d.Slice(8, Math.Min(length, 32));
        var hidpp = report[0] is 0x10 or 0x11 or 0x12 ? " (HID++)" : "";
        return $"hid{hidpp} {Convert.ToHexString(report)}";
    }
}
