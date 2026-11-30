using Microsoft.Win32.SafeHandles;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>One open HID++ interface with a single read loop: a matching reply completes the pending request, every other report is a notification.</summary>
internal sealed class HidppChannel : IDisposable
{
    private const byte LongReport = 0x11;
    private const int ReplyTimeoutMs = 700;
    private static int _nextSoftwareId;

    // Each channel needs its own software ID: replies carry it, and two channels on one device would otherwise complete each other's requests.
    private readonly byte _softwareId = (byte)(1 + (Interlocked.Increment(ref _nextSoftwareId) - 1) % 15);

    private readonly HidInfo _info;
    private readonly SafeFileHandle _handle;
    private readonly FileStream _stream;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _one = new(1);
    private readonly object _lock = new();
    private TaskCompletionSource<byte[]?>? _pending;
    private byte _pendingDevice, _pendingFeature, _pendingFunction;
    private bool _disposed;

    /// <summary>Raised on a thread-pool thread for every report that is not a reply to our own request.</summary>
    public event Action<byte[]>? Notification;
    /// <summary>Raised when the interface stops delivering reports, for example when the device is unplugged.</summary>
    public event Action? Closed;

    private HidppChannel(HidInfo info, SafeFileHandle handle)
    {
        _info = info;
        _handle = handle;
        _stream = new FileStream(handle, FileAccess.ReadWrite, 0, true);
    }

    public static HidppChannel? Open(HidInfo info)
    {
        var handle = CreateFile(info.Path, GENERIC_READ_WRITE, FILE_SHARE_READ_WRITE, 0, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, 0);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }
        var channel = new HidppChannel(info, handle);
        _ = Task.Run(channel.ReadLoop);
        return channel;
    }

    private async Task ReadLoop()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var buffer = new byte[_info.InLen];
                var read = await _stream.ReadAsync(buffer, _cts.Token).ConfigureAwait(false);
                if (read == 0) break;
                if (read < 7 || buffer[0] is not (0x10 or 0x11 or 0x12)) continue;
                if (!Complete(buffer)) Notification?.Invoke(buffer);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException) { }
        if (!_disposed) Closed?.Invoke();
    }

    private bool Complete(byte[] report)
    {
        lock (_lock)
        {
            if (_pending is null || report[1] != _pendingDevice) return false;
            if (report[2] == _pendingFeature && report[3] == _pendingFunction) _pending.TrySetResult(report);
            else if (report[2] == 0xFF && report[3] == _pendingFeature && report[4] == _pendingFunction) _pending.TrySetResult(null);
            else return false;
            return true;
        }
    }

    /// <summary>Sends one HID++ 2.0 request and returns the reply, or null on error or timeout.</summary>
    public async Task<byte[]?> Request(byte device, byte feature, int function, params byte[] args)
    {
        await _one.WaitAsync().ConfigureAwait(false);
        try
        {
            var request = new byte[_info.OutLen];
            request[0] = LongReport;
            request[1] = device;
            request[2] = feature;
            request[3] = (byte)(function << 4 | _softwareId);
            args.CopyTo(request, 4);
            var reply = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_lock)
            {
                (_pending, _pendingDevice, _pendingFeature, _pendingFunction) = (reply, device, feature, request[3]);
            }
            await _stream.WriteAsync(request, _cts.Token).ConfigureAwait(false);
            using var timeout = new CancellationTokenSource(ReplyTimeoutMs);
            using var expire = timeout.Token.Register(() => reply.TrySetResult(null));
            return await reply.Task.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException) { return null; }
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
