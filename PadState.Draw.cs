using System.Globalization;

namespace AppKeys;

// The pad's screens. Nothing here draws permanent lines or solid areas, because the OLED would keep a faint image of them.
internal sealed partial class PadState
{
    private const int GridColumns = 3, GridKeys = 9, GridWidth = 42, GridChars = 7;

    private const int HopX = 8, HopTextX = 36;

    private void DrawPress(PadCanvas canvas, long pressed)
    {
        PadAnimation.Draw(canvas, _effect, pressed / 1000.0, _key.Index);
        if (_effect == PadOptions.Critter)
        {
            PadCritter.DrawHop(canvas, pressed / 1000.0, Options.ShowKey ? HopX : (PadCanvas.Width - 22) / 2);
            if (Options.ShowKey) DrawKey(canvas, HopTextX);
        }
        else if (Options.ShowKey)
        {
            if (_effect == PadOptions.Slide) canvas.OffsetX = PadAnimation.SlideOffset(pressed);
            var right = DrawKey(canvas, 0);
            if (_effect == PadOptions.Slide) PadAnimation.SpeedLines(canvas, pressed, right);
        }
    }

    /// <param name="left">Start of the free part of the screen; the text is centered in the rest.</param>
    /// <returns>Where the key's name ends.</returns>
    private int DrawKey(PadCanvas canvas, int left)
    {
        var action = Options.ShowAction ? _keyAction : null;
        var (name, scale) = Fit(_keyName, action is null ? 3 : 2, left);
        Boxed(canvas, name, action is null ? 5 + (3 - scale) * 3 : 3, scale, left);
        if (action is not null) Boxed(canvas, Fit($"> {action}", 1, left).Text, 23, 1, left);
        return left + (PadCanvas.Width - left + PadCanvas.Measure(name, scale)) / 2;
    }

    private static void DrawVolume(PadCanvas canvas, VolumeLevel volume)
    {
        const int steps = 20, stepWidth = 6;
        var text = volume.Muted ? "Muted" : $"{volume.Percent}%";
        canvas.Text("Vol", 4, 5, 1);
        canvas.Text(text, PadCanvas.Width - 4 - PadCanvas.Measure(text, 2), 1, 2);
        for (var i = 0; i < steps; i++)
        {
            if (!volume.Muted && i * 100 < volume.Percent * steps) canvas.Fill(5 + i * stepWidth, 20, 4, 10);
            else canvas.Fill(6 + i * stepWidth, 25, 2, 1);
        }
    }

    /// <summary>The idle screen to show now. The turns go on during activity, or a pad in constant use would only ever show the first one.</summary>
    /// <param name="turnEnds">When the next screen is due.</param>
    private string IdleScreen(long now, out long turnEnds)
    {
        turnEnds = long.MaxValue;
        if (Options.Idle != PadOptions.Cycle) return Options.Idle;
        var length = Options.CycleSeconds * 1000L;
        var turn = now / length;
        turnEnds = (turn + 1) * length;
        return (turn % 3) switch { 0 => Options.Cycle1, 1 => Options.Cycle2, _ => Options.Cycle3 };
    }

    private void DrawIdle(PadCanvas canvas, string screen)
    {
        switch (screen)
        {
            case PadOptions.Keys when _codes is not null: DrawKeys(canvas, _codes); break;
            case PadOptions.Clock: DrawClock(canvas); break;
            case PadOptions.Battery: DrawBattery(canvas); break;
            default: DrawStatus(canvas); break;
        }
    }

    private void DrawStatus(PadCanvas canvas)
    {
        var (name, scale) = Fit(_profile ?? "", 2);
        canvas.Text(name, 1, scale == 2 ? 2 : 6, scale);
        canvas.Text($"Layer {_layer}", 1, 23, 1);
        if (Options.Alerts && _muted == true) canvas.Text("Mic off", 85, 23, 1);
    }

    /// <summary>What each key does now, laid out like the pad; a key without a remap shows its own name.</summary>
    private void DrawKeys(PadCanvas canvas, int[] codes)
    {
        for (var i = 0; i < Math.Min(codes.Length, GridKeys); i++)
        {
            var text = PadLabels.Find(_labels, codes[i]) ?? PadKeys.Name(codes[i], i);
            if (text.Length > GridChars) text = text[..GridChars];
            canvas.Text(text, i % GridColumns * GridWidth + (GridWidth - PadCanvas.Measure(text, 1)) / 2, 1 + i / GridColumns * 11, 1);
        }
    }

    private void DrawClock(PadCanvas canvas)
    {
        var format = CultureInfo.CurrentCulture.DateTimeFormat;
        var day = format.ShortTimePattern.Contains('H');
        var time = Time.ToString(day ? "HH:mm" : "h:mm", CultureInfo.InvariantCulture);
        var suffix = day ? "" : Time.Hour < 12 ? "AM" : "PM";
        var width = PadCanvas.Measure(time, 3) + (day ? 0 : 5 + PadCanvas.Measure(suffix, 1));
        var x = (PadCanvas.Width - width) / 2;
        canvas.Text(time, x, 5, 3);
        canvas.Text(suffix, x + PadCanvas.Measure(time, 3) + 5, 19, 1);
    }

    private void DrawBattery(PadCanvas canvas)
    {
        if (Battery is not { } mouse)
        {
            Center(canvas, "No mouse battery", 12, 1);
            return;
        }
        canvas.Frame(3, 8, 31, 16);
        canvas.Fill(34, 13, 3, 6);
        // Every other column: together with the pixel shift, no part of the bar stays lit all the time.
        for (var x = 0; x < 25 * Math.Clamp(mouse.Percent, 0, 100) / 100; x += 2) canvas.Fill(6 + x, 11, 1, 10);
        canvas.Text($"{mouse.Percent}%", 45, 3, 2);
        var name = mouse.Charging ? "Charging" : mouse.Name;
        canvas.Text(name.Length > 13 ? name[..13] : name, 45, 22, 1);
    }

    private void DrawMacro(PadCanvas canvas, PadMacro macro, long now)
    {
        var label = string.IsNullOrWhiteSpace(macro.Label) ? "Macro running" : macro.Label;
        var left = macro.WaitEnd - now;
        if (left <= 0)
        {
            Center(canvas, label, 9, 2);
            return;
        }
        canvas.Text(Fit(label, 1).Text, 1, 1, 1);
        canvas.Text(MacroActivity.FormatSeconds(left), 1, 14, 2);
        canvas.Fill(48, 18, (int)(76 * Math.Min(left, _macroWait) / _macroWait), 6);
    }

    /// <summary>Text on a cleared patch, so it stays readable on top of an animation.</summary>
    private static void Boxed(PadCanvas canvas, string text, int y, int scale, int left = 0)
    {
        var width = PadCanvas.Measure(text, scale);
        var x = left + (PadCanvas.Width - left - width) / 2;
        canvas.Fill(x - 3, y - 2, width + 6, 7 * scale + 4, false);
        canvas.Text(text, x, y, scale);
    }

    private static void Center(PadCanvas canvas, string text, int y, int largest)
    {
        var (fitted, scale) = Fit(text, largest);
        canvas.Text(fitted, (PadCanvas.Width - PadCanvas.Measure(fitted, scale)) / 2, y + (largest - scale) * 3, scale);
    }

    /// <summary>The largest size that fits, leaving room for the pixel shift; cut off when even the smallest does not.</summary>
    private static (string Text, int Scale) Fit(string text, int largest, int left = 0)
    {
        var room = PadCanvas.Width - 3 - left;
        for (var scale = largest; scale >= 1; scale--)
            if (PadCanvas.Measure(text, scale) <= room) return (text, scale);
        while (PadCanvas.Measure(text + "..", 1) > room) text = text[..^1];
        return (text.TrimEnd() + "..", 1);
    }
}
