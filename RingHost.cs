namespace AppKeys;

/// <summary>Owns the single live ring. All members run on the UI thread.</summary>
internal static class RingHost
{
    private static RingOverlay? _overlay;

    /// <summary>The ring for the active profile; set whenever the active profile or config changes.</summary>
    public static RingView View { get; set; } = RingView.Empty;

    public static bool IsOpen => _overlay is { Visible: true };

    public static void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public static void Close() => _overlay?.HideRing();

    public static bool Contains(Point screen) => _overlay is { Visible: true } o && o.Contains(screen);

    private static void Open()
    {
        if (View.Slots.All(s => s is null)) return;
        _overlay ??= new RingOverlay(Pick);
        _overlay.ShowAt(Cursor.Position, View);
    }

    // Slots always run once, whatever mode their macro was saved with.
    private static void Pick(RingSlot slot)
    {
        Close();
        if (slot.Widget is not null) { RingWidgets.Click(slot.Widget, slot.InFolder); return; }
        if (slot.Macro is null) return;
        var output = MacroCompiler.Build(new MacroDef(MacroTypes.Once, slot.Macro.Actions));
        if (output is null) return;
        output.Down();
        output.Up(() => { });
    }
}
