using Microsoft.Win32.SafeHandles;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>The raw HID interface of a QMK, VIA or Vial keyboard. One request at a time; the pad answers each with the same first two bytes.</summary>
internal sealed class PadChannel : IPadLink, IDisposable
{
    private const ushort RawUsagePage = 0xFF60, RawUsage = 0x61;
    private const int ReportBytes = PadProtocol.MessageBytes + 1; // Windows puts the report id first
    // Answers take about 3 ms; a lost one is asked for again, so a long wait would only freeze the screen.
    private const int ReplyTimeoutMs = 100;

    private readonly SafeFileHandle _handle;
    private readonly FileStream _stream;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _one = new(1);
    private readonly object _lock = new();
    private TaskCompletionSource<byte[]?>? _pending;
    private byte[] _asked = [];
    private bool _disposed;

    public event Action<byte[]>? Received;

    private PadChannel(SafeFileHandle handle)
    {
        _handle = handle;
        _stream = new FileStream(handle, FileAccess.ReadWrite, 0, true);
    }

    public static List<HidInfo> Candidates() =>
        [.. LogiDevices.ListOthers().Where(d => d is { UsagePage: RawUsagePage, Usage: RawUsage, InLen: ReportBytes, OutLen: ReportBytes })];

    public static PadChannel? Open(HidInfo info)
    {
        var handle = CreateFile(info.Path, GENERIC_READ_WRITE, FILE_SHARE_READ_WRITE, 0, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, 0);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }
        var channel = new PadChannel(handle);
        _ = Task.Run(channel.ReadLoop);
        return channel;
    }

    private async Task ReadLoop()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var buffer = new byte[ReportBytes];
                if (await _stream.ReadAsync(buffer, _cts.Token).ConfigureAwait(false) != ReportBytes) break;
                var message = buffer[1..];
                if (!Complete(message)) Received?.Invoke(message);
            }
        }
        catch (Exception) { }
        // Unplugged: fail the current and every later request at once instead of after a timeout each.
        lock (_lock)
        {
            _cts.Cancel();
            _pending?.TrySetResult(null);
        }
    }

    // Firmware without screen support answers with byte 0 set to 0xFF and the rest unchanged.
    private bool Complete(byte[] message)
    {
        lock (_lock)
        {
            if (_pending is not null && _asked[0] == PadProtocol.Vial && _asked[1] == PadProtocol.VialGetDial)
                return message[0] != PadProtocol.Command && _pending.TrySetResult(message);
            if (_pending is null || message[1] != _asked[1] || (message[0] != _asked[0] && message[0] != 0xFF)) return false;
            // A late answer to the previous part of the image.
            if (message[0] == PadProtocol.Command && message[1] == PadProtocol.Chunk && message[2] != _asked[2]) return true;
            return _pending.TrySetResult(message[0] == 0xFF ? null : message);
        }
    }

    public async Task<byte[]?> Ask(byte[] message)
    {
        await _one.WaitAsync().ConfigureAwait(false);
        try
        {
            var reply = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_lock)
            {
                if (_cts.IsCancellationRequested) return null;
                (_pending, _asked) = (reply, message);
            }
            var report = new byte[ReportBytes];
            message.CopyTo(report, 1);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            timeout.CancelAfter(ReplyTimeoutMs);
            using var expire = timeout.Token.Register(() => reply.TrySetResult(null));
            await _stream.WriteAsync(report, timeout.Token).ConfigureAwait(false);
            return await reply.Task.ConfigureAwait(false);
        }
        catch (Exception) { return null; }
        finally
        {
            lock (_lock) _pending = null;
            _one.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _stream.Dispose();
        _handle.Dispose();
    }
}
