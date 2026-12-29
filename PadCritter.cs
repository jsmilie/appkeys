namespace AppKeys;

/// <summary>The small character on the pad: it wanders, gets sleepy and falls asleep on the idle screen, and hops when a key is pressed.</summary>
internal static class PadCritter
{
    private const int Scale = 2, Left = 4, Right = 76;
    private const int StepMs = 250, SleepStepMs = 500, SleepyMs = 30_000, AsleepMs = 45_000;
    /// <summary>A sleeping critter moves on now and then, because with no timeout it would sleep in one spot and burn in.</summary>
    private const int TurnOverMs = 300_000;
    // It walks for the first part of each cycle and looks around during the rest.
    private const int CycleMs = 7000, WalkMs = 2750, WalkPixels = 22;

    private enum Mouth { Flat, Open, Small }

    private static readonly string[] Body =
        ["00111111100", "01000000010", "01000000010", "01000000010", "01000000010", "00111111100", "00100000100", "01100000110"];

    /// <param name="active">When the pad was last used, or when this screen's turn in a cycle began.</param>
    /// <param name="timeout">Milliseconds from then until the screen turns off or the turn ends, 0 for never. A short one makes it fall asleep sooner.</param>
    /// <returns>When to draw the next step. The steps are slow so the pad has time to notice every dial movement.</returns>
    public static long DrawIdle(PadCanvas canvas, long now, long active, long timeout)
    {
        var sleepy = timeout > 0 ? Math.Min(SleepyMs, timeout * 4 / 10) : SleepyMs;
        var asleep = timeout > 0 ? Math.Min(AsleepMs, timeout * 7 / 10) : AsleepMs;
        var idle = now - active;
        var step = idle >= asleep ? SleepStepMs : StepMs;
        var time = now / step * step;
        var x = Position(Math.Min(time, active + sleepy) + idle / TurnOverMs * CycleMs);

        if (idle >= asleep)
        {
            Draw(canvas, x, 15, 0, true, Mouth.Small);
            for (var i = 0; i < 3; i++)
            {
                var rise = (time / 2000.0 + i / 3.0) % 1;
                canvas.Text("z", x + 26 + (int)(rise * 14) + i, 17 - (int)(rise * 17), rise > 0.55 ? 2 : 1);
            }
        }
        else if (idle >= sleepy)
        {
            var blink = time % 2500;
            Draw(canvas, x, 14, 0, blink < 1250, blink is >= 1250 and < 2000 ? Mouth.Open : Mouth.Small);
        }
        else
        {
            var look = time % CycleMs < WalkMs ? Direction(time) : (time / 1000 % 4) switch { 1 => -1, 3 => 1, _ => 0 };
            Draw(canvas, x, 13, look, time % 3250 == 0, Mouth.Flat);
        }
        return time + step;
    }

    /// <param name="t">Seconds since the key press.</param>
    public static void DrawHop(PadCanvas canvas, double t, int x)
    {
        var up = t < PadAnimation.HopSeconds;
        Draw(canvas, x, 15 - (up ? (int)Math.Round(Math.Abs(Math.Sin(t * 2 * Math.PI / PadAnimation.HopSeconds)) * 13) : 0), 1, false, up ? Mouth.Open : Mouth.Flat);
    }

    private static long Walked(long time) => time / CycleMs * WalkPixels + Math.Min(time % CycleMs, WalkMs) * WalkPixels / WalkMs;

    private static int Position(long time)
    {
        const int range = Right - Left;
        var at = (int)(Walked(time) % (2 * range));
        return Left + (at <= range ? at : 2 * range - at);
    }

    private static int Direction(long time) => Walked(time) % (2 * (Right - Left)) < Right - Left ? 1 : -1;

    private static void Draw(PadCanvas canvas, int x, int y, int look, bool closed, Mouth mouth)
    {
        void Dot(int column, int row, int width = 1) => canvas.Fill(x + column * Scale, y + row * Scale, width * Scale, Scale);

        for (var row = 0; row < Body.Length; row++)
            for (var column = 0; column < Body[row].Length; column++)
                if (Body[row][column] == '1') Dot(column, row);

        if (closed)
        {
            Dot(2, 3, 2);
            Dot(7, 3, 2);
        }
        else
        {
            Dot(3 + look, 2);
            Dot(7 + look, 2);
        }
        if (mouth == Mouth.Flat) Dot(4, 4, 3);
        else if (mouth == Mouth.Small) Dot(5, 4);
        else
        {
            Dot(5, 3);
            Dot(4, 4);
            Dot(6, 4);
        }
    }
}
