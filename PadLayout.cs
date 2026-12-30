using System.Text.Json.Serialization;

namespace AppKeys;

/// <summary>
/// What every key and dial of a pad sends on its first layer, as QMK keycodes. Keys come first (the dials' push buttons are the last of them),
/// then two codes per dial: turned left and turned right.
/// </summary>
internal sealed record PadLayout(string Name, int Dials, int[] Codes)
{
    private const int MaxCodes = 128;

    // keymaps/vial/keymap.c in the Ladispad repo.
    private static readonly PadLayout Ladispad = new("LadisPad", 2, [0x68, 0x69, 0x6A, 0x6B, 0x6C, 0x6D, 0xE0, 0x6E, 0x6F, 0x4A, 0xA8, 0xFA, 0xF9, 0xAA, 0xA9]);

    [JsonIgnore] public int Keys => Codes.Length - 2 * Dials;

    [JsonIgnore] public bool Valid => Name is not null && Codes is { Length: > 0 and <= MaxCodes } && Dials >= 0 && Keys >= Dials && Codes.All(c => c is >= 0 and <= 0xFFFF);

    public bool SameShape(PadLayout other) => Dials == other.Dials && Codes.Length == other.Codes.Length;

    public bool SameCodes(PadLayout other) => Dials == other.Dials && Codes.AsSpan().SequenceEqual(other.Codes);

    public PadLayout With(int slot, int code)
    {
        var codes = (int[])Codes.Clone();
        codes[slot] = code;
        return this with { Codes = codes };
    }

    /// <summary>The layout in the pad's firmware, or null for a pad AppKeys does not know.</summary>
    public PadLayout? Default() => Name == Ladispad.Name && SameShape(Ladispad) ? Ladispad : null;
}

/// <summary>Reads and writes a layout with the commands VIA and Vial use. The pad stores every change itself.</summary>
internal static class PadLayoutIo
{
    private const byte GetKey = 0x04, SetKey = 0x05, SetDial = 0x04;
    private const int DialReads = 6;

    /// <returns>Null when the pad does not tell.</returns>
    public static async Task<PadLayout?> Read(IPadLink link, byte[] hello, string name)
    {
        int keys = hello[7], dials = hello[8];
        var codes = new int[keys + 2 * dials];
        for (var i = 0; i < keys; i++)
        {
            if (await link.Request(Message(GetKey, 0, 0, (byte)i)).ConfigureAwait(false) is not { } reply || reply[3] != i) return null;
            codes[i] = reply[4] << 8 | reply[5];
        }
        for (var i = 0; i < dials; i++)
        {
            if (await ReadDial(link, (byte)i).ConfigureAwait(false) is not { } dial) return null;
            (codes[keys + 2 * i], codes[keys + 2 * i + 1]) = dial;
        }
        var layout = new PadLayout(name, dials, codes);
        return layout.Valid ? layout : null;
    }

    // This answer does not repeat the question, so a late answer to an earlier one looks the same. Two equal answers in a row settle it.
    private static async Task<(int Left, int Right)?> ReadDial(IPadLink link, byte dial)
    {
        (int, int)? last = null;
        for (var i = 0; i < DialReads; i++)
        {
            if (await link.Request(Message(PadProtocol.Vial, PadProtocol.VialGetDial, 0, dial)).ConfigureAwait(false) is not { } reply) return null;
            var now = (reply[0] << 8 | reply[1], reply[2] << 8 | reply[3]);
            if (last == now) return now;
            last = now;
        }
        return null;
    }

    public static async Task<bool> Write(IPadLink link, PadLayout from, PadLayout to)
    {
        for (var i = 0; i < to.Codes.Length; i++)
        {
            if (from.Codes[i] == to.Codes[i]) continue;
            byte high = (byte)(to.Codes[i] >> 8), low = (byte)to.Codes[i];
            var step = i - to.Keys;
            var message = step < 0
                ? Message(SetKey, 0, 0, (byte)i, high, low)
                : Message(PadProtocol.Vial, SetDial, 0, (byte)(step / 2), (byte)(step % 2), high, low);
            if (await link.Request(message).ConfigureAwait(false) is null) return false;
        }
        return true;
    }

    private static byte[] Message(params byte[] bytes)
    {
        var message = new byte[PadProtocol.MessageBytes];
        bytes.CopyTo(message, 0);
        return message;
    }
}
