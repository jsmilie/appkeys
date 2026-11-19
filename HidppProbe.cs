using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>Read-only HID++ 2.0 queries: feature list, device name and the reprogrammable controls table. Nothing is ever diverted or written to the device state.</summary>
internal static class HidppProbe
{
    private const byte LongReport = 0x11;
    private const byte SoftwareId = 0x07;
    private const int ReplyTimeoutMs = 700;
    private const ushort FeatureSet = 0x0001;
    private const ushort DeviceName = 0x0005;
    private const ushort ReprogControlsV4 = 0x1B04;

    private static readonly Dictionary<ushort, string> KnownFeatures = new()
    {
        [0x0001] = "FeatureSet", [0x0003] = "DeviceFwVersion", [0x0005] = "DeviceName", [0x1000] = "BatteryStatus",
        [0x1004] = "UnifiedBattery", [0x1B04] = "ReprogControlsV4", [0x2110] = "SmartShift", [0x2121] = "HiResWheel",
        [0x2201] = "AdjustableDpi", [0x1814] = "ChangeHost", [0x4521] = "DisableKeysByUsage", [0x8100] = "OnboardProfiles",
    };

    private readonly record struct Reply(byte[]? Data, string? Error);

    public static async Task QueryAsync(HidInfo info, Action<string> log, CancellationToken ct)
    {
        using var handle = CreateFile(info.Path, GENERIC_READ_WRITE, FILE_SHARE_READ_WRITE, 0, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, 0);
        if (handle.IsInvalid)
        {
            log($"  HID++ skipped for PID {info.Pid:X4}: cannot open the interface ({LogiDevices.Win32Message()}).");
            return;
        }
        using var stream = new FileStream(handle, FileAccess.ReadWrite, 0, true);
        // A receiver hosts up to six devices at indexes 1-6; a direct (wired or Bluetooth) device answers on 0xFF.
        byte[] indexes = info.IsReceiver ? [1, 2, 3, 4, 5, 6] : [0xFF, 0x00];
        var found = false;
        foreach (var index in indexes)
        {
            if (ct.IsCancellationRequested) return;
            var probe = await Request(stream, info, index, 0, 0, [0x00, 0x01], ct);
            if (probe.Data is null)
            {
                if (!info.IsReceiver && index == indexes[^1] && !found) log($"  PID {info.Pid:X4}: no HID++ reply ({probe.Error}).");
                continue;
            }
            found = true;
            await DescribeDevice(stream, info, index, log, ct);
            if (!info.IsReceiver) break;
        }
        if (info.IsReceiver && !found) log($"  Receiver PID {info.Pid:X4}: no paired device answered over HID++.");
    }

    private static async Task DescribeDevice(FileStream stream, HidInfo info, byte index, Action<string> log, CancellationToken ct)
    {
        log($"  Device index {index} on PID {info.Pid:X4} answers HID++.");
        var set = await FeatureIndex(stream, info, index, FeatureSet, ct);
        if (set is null) { log("    Feature list unavailable."); return; }
        var count = (await Request(stream, info, index, set.Value, 0, [], ct)).Data?[4] ?? 0;
        var features = new Dictionary<ushort, byte>();
        for (byte i = 1; i <= count && !ct.IsCancellationRequested; i++)
        {
            var reply = (await Request(stream, info, index, set.Value, 1, [i], ct)).Data;
            if (reply is null) continue;
            var id = (ushort)(reply[4] << 8 | reply[5]);
            features[id] = i;
            log($"    feature {i}: 0x{id:X4} {(KnownFeatures.TryGetValue(id, out var n) ? n : "")}".TrimEnd());
        }
        if (features.TryGetValue(DeviceName, out var nameIndex)) await LogName(stream, info, index, nameIndex, log, ct);
        if (features.TryGetValue(ReprogControlsV4, out var controlsIndex)) await LogControls(stream, info, index, controlsIndex, log, ct);
        else log("    No ReprogControlsV4 (0x1B04) on this device.");
    }

    private static async Task LogName(FileStream stream, HidInfo info, byte index, byte feature, Action<string> log, CancellationToken ct)
    {
        var length = (await Request(stream, info, index, feature, 0, [], ct)).Data?[4] ?? 0;
        var name = new System.Text.StringBuilder();
        while (name.Length < length && !ct.IsCancellationRequested)
        {
            var chunk = (await Request(stream, info, index, feature, 1, [(byte)name.Length], ct)).Data;
            if (chunk is null) break;
            var part = System.Text.Encoding.ASCII.GetString(chunk, 4, Math.Min(16, length - name.Length)).TrimEnd('\0');
            if (part.Length == 0) break;
            name.Append(part);
        }
        log($"    name: {name}");
    }

    private static async Task LogControls(FileStream stream, HidInfo info, byte index, byte feature, Action<string> log, CancellationToken ct)
    {
        var count = (await Request(stream, info, index, feature, 0, [], ct)).Data?[4] ?? 0;
        log($"    {count} reprogrammable controls (CID, TID, flags):");
        for (byte i = 0; i < count && !ct.IsCancellationRequested; i++)
        {
            var d = (await Request(stream, info, index, feature, 1, [i], ct)).Data;
            if (d is null) { log($"    control {i}: no reply"); continue; }
            var flags = d[8];
            var traits = string.Join(", ", new[] { (0x10, "reprogrammable"), (0x20, "divertable"), (0x40, "persistently divertable"), (0x80, "virtual") }
                .Where(t => (flags & t.Item1) != 0).Select(t => t.Item2));
            log($"    control {i}: CID 0x{d[4] << 8 | d[5]:X4} TID 0x{d[6] << 8 | d[7]:X4} flags 0x{flags:X2}/0x{d[12]:X2} group {d[10]} {traits}");
        }
    }

    private static async Task<byte?> FeatureIndex(FileStream stream, HidInfo info, byte index, ushort feature, CancellationToken ct)
    {
        var reply = (await Request(stream, info, index, 0, 0, [(byte)(feature >> 8), (byte)feature], ct)).Data;
        return reply is null || reply[4] == 0 ? null : reply[4];
    }

    private static async Task<Reply> Request(FileStream stream, HidInfo info, byte device, byte feature, int function, byte[] args, CancellationToken ct)
    {
        var request = new byte[info.OutLen];
        request[0] = LongReport;
        request[1] = device;
        request[2] = feature;
        request[3] = (byte)(function << 4 | SoftwareId);
        args.CopyTo(request, 4);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ReplyTimeoutMs);
        try
        {
            await stream.WriteAsync(request, timeout.Token);
            while (true)
            {
                var buffer = new byte[info.InLen];
                var read = await stream.ReadAsync(buffer, timeout.Token);
                if (read < 7 || buffer[0] is not (0x10 or 0x11 or 0x12) || buffer[1] != device) continue;
                if (buffer[2] == feature && buffer[3] == request[3]) return new Reply(buffer, null);
                if (buffer[2] == 0xFF && buffer[3] == feature && buffer[4] == request[3]) return new Reply(null, $"error 0x{buffer[5]:X2}");
                if (buffer[2] == 0x8F) return new Reply(null, $"HID++ 1.0 error 0x{buffer[6]:X2}");
            }
        }
        catch (OperationCanceledException) { return new Reply(null, "timeout"); }
        catch (IOException ex) { return new Reply(null, ex.Message); }
    }
}
