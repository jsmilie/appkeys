namespace AppKeys;

/// <summary>A 128x32 one-color image in the OLED's own byte order: one byte per 8-pixel column of a page, bit 0 on top.</summary>
internal sealed class PadCanvas
{
    public const int Width = 128, Height = 32, Size = Width * Height / 8;
    private const int GlyphWidth = 5, GlyphHeight = 7, Advance = 6;

    public byte[] Bytes { get; } = new byte[Size];

    public bool this[int x, int y] => (Bytes[y / 8 * Width + x] >> (y % 8) & 1) != 0;

    /// <summary>Added to every position drawn from now on.</summary>
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }

    private void Set(int x, int y, bool on = true)
    {
        (x, y) = (x + OffsetX, y + OffsetY);
        if (x is < 0 or >= Width || y is < 0 or >= Height) return;
        var bit = (byte)(1 << (y % 8));
        if (on) Bytes[y / 8 * Width + x] |= bit;
        else Bytes[y / 8 * Width + x] &= (byte)~bit;
    }

    public void Fill(int x, int y, int width, int height, bool on = true)
    {
        for (var i = 0; i < width * height; i++) Set(x + i % width, y + i / width, on);
    }

    public void Frame(int x, int y, int width, int height)
    {
        Fill(x, y, width, height);
        Fill(x + 1, y + 1, width - 2, height - 2, false);
    }

    public static int Measure(string text, int scale) => text.Length == 0 ? 0 : (text.Length * Advance - 1) * scale;

    /// <summary>Draws text with its top left corner at x, y. The font has capitals only.</summary>
    public void Text(string text, int x, int y, int scale)
    {
        foreach (var c in text)
        {
            var glyph = Glyph(char.ToUpperInvariant(c));
            for (var column = 0; column < GlyphWidth; column++)
                for (var row = 0; row < GlyphHeight; row++)
                {
                    if ((glyph >> ((GlyphWidth - 1 - column) * 8 + row) & 1) == 0) continue;
                    for (var i = 0; i < scale * scale; i++) Set(x + column * scale + i % scale, y + row * scale + i / scale);
                }
            x += Advance * scale;
        }
    }

    // Five columns, left to right, one byte each; bit 0 is the top row.
    private static ulong Glyph(char c) => c switch
    {
        ' ' => 0,
        '0' => 0x3E5149453E, '1' => 0x00427F4000, '2' => 0x4261514946, '3' => 0x2141454B31, '4' => 0x1814127F10,
        '5' => 0x2745454539, '6' => 0x3C4A494930, '7' => 0x0171090503, '8' => 0x3649494936, '9' => 0x064949291E,
        'A' => 0x7E1111117E, 'B' => 0x7F49494936, 'C' => 0x3E41414122, 'D' => 0x7F4141221C, 'E' => 0x7F49494941,
        'F' => 0x7F09090901, 'G' => 0x3E4149497A, 'H' => 0x7F0808087F, 'I' => 0x00417F4100, 'J' => 0x2040413F01,
        'K' => 0x7F08142241, 'L' => 0x7F40404040, 'M' => 0x7F020C027F, 'N' => 0x7F0408107F, 'O' => 0x3E4141413E,
        'P' => 0x7F09090906, 'Q' => 0x3E4151215E, 'R' => 0x7F09192946, 'S' => 0x4649494931, 'T' => 0x01017F0101,
        'U' => 0x3F4040403F, 'V' => 0x1F2040201F, 'W' => 0x3F4038403F, 'X' => 0x6314081463, 'Y' => 0x0708700807,
        'Z' => 0x6151494543,
        '-' => 0x0808080808, '_' => 0x4040404040, '+' => 0x08083E0808, '=' => 0x1414141414, '.' => 0x0060600000,
        ',' => 0x0050300000, ':' => 0x0036360000, '/' => 0x2010080402, '\\' => 0x0204081020, '\'' => 0x0005030000,
        '!' => 0x00005F0000, '#' => 0x147F147F14, '&' => 0x3649552250, '(' => 0x001C224100, ')' => 0x0041221C00,
        '[' => 0x007F414100, ']' => 0x0041417F00, ';' => 0x0056360000, '`' => 0x0001020400, '%' => 0x2313086462, '>' => 0x0041221408,
        _ => 0x0201510906,
    };
}
