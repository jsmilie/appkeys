namespace AppKeys;

/// <summary>Folder slots: clicking (or hovering for DwellMs) opens an arc of children that points away from the ring center.</summary>
internal sealed partial class RingOverlay
{
    private const int DwellMs = 125;
    private const float DimAlpha = 0.4f;

    private readonly System.Windows.Forms.Timer _dwell = new() { Interval = DwellMs };
    private Node? _open;
    private List<Node> _kids = [];
    private DateTime _kidsOpened;
    private float _kidProgress = 1;

    private void InitFolders() => _dwell.Tick += (_, _) =>
    {
        _dwell.Stop();
        if (_hover is { } h && OpensArc(h))
        {
            if (h.Slot.Folder) OpenFolder(h); else OpenWindows(h);
        }
    };

    private void ResetFolders()
    {
        _dwell.Stop();
        _open = null;
        _kids = [];
        _kidProgress = 1;
    }

    // Reversed so child 0 sits on the same side as the first child in the editor's left-to-right arc.
    private List<RingPoint> ArcFor(RingPoint at, int count) => [.. RingLayout.Arc(at, count, _view.Compact, RingLayout.AwayFrom(at)).AsEnumerable().Reverse()];

    private void OpenFolder(Node folder) => OpenArc(folder, [.. (folder.Slot.Children ?? []).Where(c => !RingWidgets.Hidden(c)).Select(c => new Node(c with { InFolder = true }, default, 0))]);

    private void OpenArc(Node parent, List<Node> kids)
    {
        float s = DeviceDpi / 96f;
        var at = new RingPoint((parent.Center.X - CenterPoint.X) / s, (parent.Center.Y - CenterPoint.Y) / s);
        _open = parent;
        _kids = [.. ArcFor(at, kids.Count).Select((p, i) =>
            kids[i] with { Center = new PointF(CenterPoint.X + (float)p.X * s, CenterPoint.Y + (float)p.Y * s), Radius = (float)RingLayout.SlotSizeFor(_view.Compact) / 2 * s })];
        _kidsOpened = DateTime.UtcNow;
        _kidProgress = _view.Motion ? 0 : 1;
        if (_view.Motion) _anim.Start();
        Render();
    }

    private void CloseFolder()
    {
        ResetFolders();
        Render();
    }

    // Largest distance any folder arc reaches from the ring center, in layout units.
    private double FolderExtent()
    {
        double extent = 0;
        for (int i = 0; i < RingLayout.Count; i++)
        {
            if (_view.Slots[i] is not { } slot) continue;
            int count = slot.Folder ? slot.Children?.Count ?? 0 : IsMinimizer(slot) ? MinimizedWindows.Max : AppPathOf(slot) is null ? 0 : WindowList.Max;
            if (count == 0) continue;
            var at = RingLayout.Scale(RingLayout.At(_view.Layout, i, _view.Points), _view.Compact);
            foreach (var p in ArcFor(at, count)) extent = Math.Max(extent, Math.Max(Math.Abs(p.X), Math.Abs(p.Y)));
        }
        return extent;
    }

    private void DrawKids(Graphics g, float s)
    {
        float e = EaseOutBack(_kidProgress), alpha = Math.Clamp(_kidProgress * 2f, 0, 1);
        var from = _open!.Center;
        foreach (var n in _kids)
        {
            var c = new PointF(from.X + (n.Center.X - from.X) * e, from.Y + (n.Center.Y - from.Y) * e);
            DrawNode(g, s, n, c, n.Radius * Math.Max(e, 0.05f), n == _hover && _kidProgress >= 1, alpha);
        }
    }
}
