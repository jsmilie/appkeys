namespace AppKeys;

/// <summary>Short effects played on the pad's screen when one of its keys is pressed.</summary>
internal static class PadAnimation
{
    public const double HopSeconds = 0.8;
    // The pad needs about 60 ms for a full image, so anything much faster only shows a few frames.
    private const int StepMs = 25, EffectMs = 900, SlideInMs = 400, LinesGoneMs = 600, SlideOutMs = 1000;

    private static readonly string[] Pool = [PadOptions.Slide, PadOptions.Sparkle, PadOptions.Ripple, PadOptions.Burst];

    /// <summary>The effect for one key press. Random never plays the same one twice in a row.</summary>
    /// <param name="named">Whether the key's name is shown; Slide moves the name, so without one it has nothing to do.</param>
    public static string Choose(string option, string previous, bool named)
    {
        if (option != PadOptions.Random) return option == PadOptions.Slide && !named ? PadOptions.None : option;
        var choices = Pool.Where(e => e != previous && (named || e != PadOptions.Slide)).ToArray();
        return choices[System.Random.Shared.Next(choices.Length)];
    }

    /// <summary>Milliseconds after the press at which the effect needs the next redraw, or null when it is over.</summary>
    public static long? NextMs(string effect, long pressed) => effect switch
    {
        PadOptions.None => null,
        PadOptions.Slide => pressed is >= LinesGoneMs and < SlideOutMs ? SlideOutMs : pressed + StepMs,
        PadOptions.Critter => pressed < HopSeconds * 1000 ? pressed + StepMs : null,
        _ => pressed < EffectMs ? pressed + StepMs : null,
    };

    /// <summary>How far the key's name is from its place: in from the right with a small overshoot, then out to the left.</summary>
    public static int SlideOffset(long pressed)
    {
        if (pressed < SlideInMs)
        {
            var p = (double)pressed / SlideInMs - 1;
            return (int)Math.Round(-(2.7 * p * p * p + 1.7 * p * p) * PadCanvas.Width);
        }
        var leaving = Math.Max(pressed - SlideOutMs, 0) / (double)(PadState.KeyMs - SlideOutMs);
        return -(int)Math.Round(leaving * leaving * PadCanvas.Width);
    }

    /// <summary>Lines trailing behind a name that slides in; they catch up with it once it stops. All of them are drawn or none, because one alone looks like a glitch.</summary>
    /// <param name="right">Where the name ends.</param>
    public static void SpeedLines(PadCanvas canvas, long pressed, int right)
    {
        const int gap = 4, longest = 18, shortest = 4;
        int[] indent = [0, 7, 3, 10];
        var room = PadCanvas.Width - (right + canvas.OffsetX + gap + indent.Max());
        var length = Math.Min(room, pressed < SlideInMs ? longest : (int)(longest * (LinesGoneMs - pressed) / (LinesGoneMs - SlideInMs)));
        if (length < shortest) return;
        for (var i = 0; i < indent.Length; i++) canvas.Fill(right + gap + indent[i], 7 + i * 5, length, 1);
    }

    /// <param name="t">Seconds since the press.</param>
    /// <param name="index">Which key, so a ripple starts where the key sits on the pad.</param>
    public static void Draw(PadCanvas canvas, string effect, double t, int index)
    {
        if (t * 1000 >= EffectMs) return;
        switch (effect)
        {
            case PadOptions.Ripple: Ripple(canvas, t, index); break;
            case PadOptions.Burst: Burst(canvas, t); break;
            case PadOptions.Sparkle: Sparkle(canvas, t, index); break;
        }
    }

    // Three columns of three keys, then the two knobs.
    private static void Ripple(PadCanvas canvas, double t, int index)
    {
        var (cx, cy) = index < 9 ? (24 + index % 3 * 40, 5 + index / 3 * 11) : (index == 9 ? 44 : 84, 16);
        for (var delay = 0; delay <= 28; delay += 14)
        {
            var radius = t * 90 - delay;
            if (radius <= 1) continue;
            var points = Math.Max(8, (int)(radius * 6.3));
            for (var i = 0; i < points; i++)
            {
                var angle = i * Math.Tau / points;
                canvas.Fill((int)Math.Round(cx + radius * Math.Cos(angle)), (int)Math.Round(cy + radius * Math.Sin(angle)), 1, 1);
            }
        }
    }

    private static void Burst(PadCanvas canvas, double t)
    {
        for (var n = 0; n < 26; n++)
        {
            double angle = n * 2.4, speed = 26 + n * 17 % 40;
            var size = n % 3 == 0 ? 2 : 1;
            canvas.Fill((int)Math.Round(64 + Math.Cos(angle) * speed * t * 1.6), (int)Math.Round(16 + Math.Sin(angle) * speed * t * 0.8 + t * t * 14), size, size);
        }
    }

    // Each star waits, grows and goes out on its own beat; the key picks where they are.
    private static void Sparkle(PadCanvas canvas, double t, int index)
    {
        for (var i = 0; i < 16; i++)
        {
            var beat = (t * 1.5 + i * 0.137) % 1;
            var size = beat < 0.25 ? 0 : beat < 0.5 ? 1 : beat < 0.7 ? 2 : -1;
            if (size < 0) continue;
            int x = (i * 47 + index * 13) % 126, y = (i * 19 + index * 7) % 30;
            canvas.Fill(x - size, y, size * 2 + 1, 1);
            canvas.Fill(x, y - size, 1, size * 2 + 1);
        }
    }
}
