namespace AppKeys;

/// <summary>A connected pad that answers 32-byte messages. Separate from the USB code so the session can be tested with a fake.</summary>
internal interface IPadLink
{
    /// <summary>Sends a message and returns the answer to it, or null when none came.</summary>
    Task<byte[]?> Ask(byte[] message);
    /// <summary>Raised on any thread for a message the pad sent by itself.</summary>
    event Action<byte[]>? Received;
}

/// <summary>Message layout shared with keymaps/vial/screen.h in the Ladispad repo. Keep both in sync.</summary>
internal static class PadProtocol
{
    public const int MessageBytes = 32, ChunkBytes = 28, Version = 1;
    public const byte Command = 0xA0, Hello = 0, Chunk = 1, Display = 2, Key = 3;
    /// <summary>State byte of a Key message for one step of a dial.</summary>
    public const byte Turned = 2;
    private const int Attempts = 5;

    /// <summary>
    /// Asks until an answer comes. The pad holds one outgoing message, so an answer is lost when a key report goes out at the same moment.
    /// The question did arrive, and every message can be repeated safely.
    /// </summary>
    public static async Task<byte[]?> Request(this IPadLink link, byte[] message)
    {
        for (var i = 0; i < Attempts; i++)
            if (await link.Ask(message).ConfigureAwait(false) is { } reply) return reply;
        return null;
    }

    public static byte[] Message(byte sub, params byte[] args)
    {
        var message = new byte[MessageBytes];
        (message[0], message[1]) = (Command, sub);
        args.CopyTo(message, 2);
        return message;
    }

    /// <summary>VIA's own command: the keycode a key sends on a layer.</summary>
    public const byte ViaGetKeycode = 0x04;

    /// <summary>Keycodes of the pad's keys, which come before the knobs in its single row; null when the pad does not tell.</summary>
    public static async Task<int[]?> ReadKeys(IPadLink link, byte[] hello)
    {
        var codes = new int[Math.Max(hello[7] - hello[8], 0)];
        for (var i = 0; i < codes.Length; i++)
        {
            var message = new byte[MessageBytes];
            (message[0], message[3]) = (ViaGetKeycode, (byte)i);
            if (await link.Request(message).ConfigureAwait(false) is not { } reply || reply[3] != i) return null;
            codes[i] = reply[4] << 8 | reply[5];
        }
        return codes;
    }

    /// <summary>True when the answer to Hello describes a pad this version can draw on.</summary>
    public static bool Supported(byte[]? hello) =>
        hello is not null && hello[0] == Command && hello[2] == 'A' && hello[3] == 'K' && hello[4] == Version
        && hello[5] == PadCanvas.Width && hello[6] == PadCanvas.Height;
}

/// <summary>Keeps one pad's screen equal to the current frame, sending only the parts that changed.</summary>
internal sealed class PadSession
{
    /// <summary>The firmware goes dark after 15 s of silence, so a static image still needs a regular message.</summary>
    public const int KeepAliveMs = 4000;

    private readonly IPadLink _link;
    private readonly Func<PadFrame> _frame;
    private readonly Action<PadPress> _pressed;
    private readonly object _keyLock = new();
    private byte[]? _sent;
    private (bool On, byte Brightness)? _display;
    private long _lastDisplay;
    private int _pressCount = -1;

    public PadSession(IPadLink link, Func<PadFrame> frame, Action<PadPress> pressed)
    {
        (_link, _frame, _pressed) = (link, frame, pressed);
        _link.Received += OnReceived;
    }

    public void Detach() => _link.Received -= OnReceived;

    /// <summary>Brings the pad up to date. Returns the wait until the next call in milliseconds, or -1 when the pad stopped answering.</summary>
    public async Task<int> Update(long now)
    {
        var frame = _frame();
        if (frame.On && !await SendImage(frame.Image).ConfigureAwait(false)) return -1;

        var display = (frame.On, frame.Brightness);
        if (_display != display || now - _lastDisplay >= KeepAliveMs)
        {
            var message = PadProtocol.Message(PadProtocol.Display, (byte)(frame.On ? 1 : 0), frame.Brightness);
            var reply = await _link.Ask(message).ConfigureAwait(false);
            // The pad reports a new session only once, so a lost answer may have been that report.
            var lost = reply is null;
            reply ??= await _link.Request(message).ConfigureAwait(false);
            if (reply is null) return -1;
            var first = _display is null;
            (_display, _lastDisplay) = (display, now);
            await CheckPresses(reply[5]).ConfigureAwait(false);
            // The pad gave up on us in between (for example during sleep) and may have drawn its logo over the image.
            if ((reply[4] == 1 || lost) && !first && _sent is not null)
            {
                _sent = null;
                return 0;
            }
        }
        return (int)Math.Clamp(Math.Min(frame.NextMs, _lastDisplay + KeepAliveMs - now), 1, KeepAliveMs);
    }

    /// <summary>Turns the screen off when AppKeys lets go of the pad.</summary>
    public Task Close() => _link.Request(PadProtocol.Message(PadProtocol.Display, 0, 0));

    private async Task<bool> SendImage(byte[] image)
    {
        var sent = _sent;
        for (var chunk = 0; chunk * PadProtocol.ChunkBytes < image.Length; chunk++)
        {
            var start = chunk * PadProtocol.ChunkBytes;
            var length = Math.Min(PadProtocol.ChunkBytes, image.Length - start);
            var part = image.AsSpan(start, length);
            if (sent is not null && part.SequenceEqual(sent.AsSpan(start, length))) continue;
            var message = PadProtocol.Message(PadProtocol.Chunk, (byte)chunk);
            part.CopyTo(message.AsSpan(4));
            // Unknown until the whole image arrived, so a failure halfway leads to a full resend.
            _sent = null;
            if (await _link.Request(message).ConfigureAwait(false) is not { } reply) return false;
            await CheckPresses(reply[3]).ConfigureAwait(false);
        }
        _sent = image;
        return true;
    }

    // The pad drops a key report when its USB buffer is busy. Every answer carries its press counter, so a gap is noticed and the key is asked for.
    private async Task CheckPresses(byte count)
    {
        bool missed;
        lock (_keyLock)
        {
            missed = _pressCount >= 0 && _pressCount != count;
            if (_pressCount < 0) _pressCount = count;
        }
        if (missed && await _link.Request(PadProtocol.Message(PadProtocol.Key)).ConfigureAwait(false) is { } key) OnReceived(key);
    }

    private void OnReceived(byte[] message)
    {
        if (message[0] != PadProtocol.Command || message[1] != PadProtocol.Key) return;
        lock (_keyLock)
        {
            if (message[6] == _pressCount) return;
            _pressCount = message[6];
        }
        _pressed(new PadPress(message[2], message[4] << 8 | message[5], message[3] == PadProtocol.Turned));
    }
}
