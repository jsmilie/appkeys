namespace AppKeys;

/// <summary>Node positions for each ring layout. Mirrored in Web/js/ring/layout.js; keep both in sync.</summary>
internal static class RingLayout
{
    public const string Circle = "circle", Square = "square", Oval = "oval", Star = "star", Free = "free";
    public const int Count = 8;
    public const int MaxChildren = 5;
    public const double SlotSize = 52, CompactSlotSize = 40, CompactScale = 0.75, MaxRadius = 160, MinGap = 60, ArcR = 120, ArcStepDeg = 28;
    private const double CircleR = 110, OvalX = 150, OvalY = 90, SquareH = 105, StarOuter = 125, StarInner = 68;

    public static bool IsLayout(string? name) => name is Circle or Square or Oval or Star or Free;
    public static double SlotSizeFor(bool compact) => compact ? CompactSlotSize : SlotSize;
    public static RingPoint Scale(RingPoint point, bool compact) => compact ? new(point.X * CompactScale, point.Y * CompactScale) : point;

    public static RingPoint At(string layout, int i, IReadOnlyList<RingPoint> free)
    {
        if (layout == Free && i < free.Count) return Clamp(free[i]);
        double a = -Math.PI / 2 + i * 2 * Math.PI / Count;
        switch (layout)
        {
            case Oval: return new(OvalX * Math.Cos(a), OvalY * Math.Sin(a));
            case Star:
                var r = i % 2 == 1 ? StarInner : StarOuter;
                return new(r * Math.Cos(a), r * Math.Sin(a));
            case Square:
                double t = ((double)i / Count * 4 + 0.5) % 4, f = (t - Math.Floor(t)) * 2 * SquareH;
                return (int)t switch
                {
                    0 => new(-SquareH + f, -SquareH),
                    1 => new(SquareH, -SquareH + f),
                    2 => new(SquareH - f, SquareH),
                    _ => new(-SquareH, SquareH - f),
                };
            default: return new(CircleR * Math.Cos(a), CircleR * Math.Sin(a));
        }
    }

    private static RingPoint Clamp(RingPoint p)
    {
        var len = Math.Sqrt(p.X * p.X + p.Y * p.Y);
        return len <= MaxRadius || len == 0 ? p : new(p.X * MaxRadius / len, p.Y * MaxRadius / len);
    }

    /// <summary>Drops bad saved data: unknown layout, non-finite or out-of-range points, and points that overlap an earlier one.</summary>
    public static void Sanitize(RingConfig ring)
    {
        if (!IsLayout(ring.Layout)) ring.Layout = Circle;
        var kept = new List<RingPoint>();
        foreach (var p in ring.Points.Take(Count))
        {
            var c = double.IsFinite(p.X) && double.IsFinite(p.Y) ? Clamp(p) : At(Circle, kept.Count, []);
            if (kept.Any(k => Math.Sqrt((k.X - c.X) * (k.X - c.X) + (k.Y - c.Y) * (k.Y - c.Y)) < MinGap))
                c = At(Circle, kept.Count, []);
            kept.Add(c);
        }
        ring.Points = kept;
    }

    /// <summary>Points for count nodes on an arc around origin, centered on direction dir (radians). Mirrored in layout.js.</summary>
    public static List<RingPoint> Arc(RingPoint origin, int count, bool compact, double dir) =>
        [.. Enumerable.Range(0, count).Select(i =>
        {
            var a = dir + (i - (count - 1) / 2.0) * ArcStepDeg * Math.PI / 180;
            var radius = compact ? ArcR * CompactScale : ArcR;
            return new RingPoint(origin.X + radius * Math.Cos(a), origin.Y + radius * Math.Sin(a));
        })];

    /// <summary>Direction from the ring center out through p; up when p is at the center.</summary>
    public static double AwayFrom(RingPoint p) => Math.Sqrt(p.X * p.X + p.Y * p.Y) < 1 ? -Math.PI / 2 : Math.Atan2(p.Y, p.X);

    public static List<RingSlot> CleanSlots(IEnumerable<RingSlot> slots, bool keepBlank, bool allowFolders = true)
    {
        var seen = new HashSet<int>();
        var result = new List<RingSlot>();
        foreach (var s in slots)
        {
            if (s.Pos is < 0 or >= Count || !seen.Add(s.Pos)) continue;
            if (s.Folder && !s.Blank && allowFolders)
            {
                var kids = CleanSlots(s.Children ?? [], keepBlank: false, allowFolders: false).Take(MaxChildren).Select((c, i) => c with { Pos = i }).ToList();
                result.Add(new RingSlot(s.Pos, Cut(s.Label, 40), Cut(s.Icon, 260), null, false, true, kids));
                continue;
            }
            if (s.Widget is not null && !s.Blank && RingWidgets.IsKnown(s.Widget))
            {
                var icons = s.Icons?.Where(kv => kv.Key.Length <= 40 && kv.Value.Length is > 0 and <= 260).Take(4).ToDictionary(kv => kv.Key, kv => kv.Value);
                result.Add(new RingSlot(s.Pos, Cut(s.Label, 40), "", null, Widget: s.Widget, Icons: icons is { Count: > 0 } ? icons : null));
                continue;
            }
            var macro = s.Macro is null ? null : ConfigMapper.CleanMacro(s.Macro);
            // A slot that reopened the ring would loop, so ring blocks are dropped from slot macros.
            if (macro is not null) macro = ConfigMapper.CleanMacro(new MacroDef(macro.Mode, macro.Actions.Where(a => a.Type != MacroTypes.Ring).ToList()));
            if (s.Blank && !keepBlank) continue;
            if (!s.Blank && macro is null) continue;
            result.Add(new RingSlot(s.Pos, Cut(s.Label, 40), Cut(s.Icon, 260), s.Blank ? null : macro, s.Blank));
        }
        return [.. result.OrderBy(s => s.Pos)];
    }

    private static string Cut(string? text, int max) => (text ?? "").Length > max ? text![..max] : text ?? "";
}
