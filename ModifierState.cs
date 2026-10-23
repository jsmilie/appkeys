using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>
/// Physical modifier state, built from non-injected hook events only. GetAsyncKeyState is not used for this
/// because our own injected modifier releases would change what it reports.
/// </summary>
internal sealed class ModifierState
{
    private static readonly int[] Keys = [0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C];
    private int _bits;

    private static int Bit(int vk) => vk switch
    {
        0xA0 => 1, 0xA1 => 2, 0xA2 => 4, 0xA3 => 8, 0xA4 => 16, 0xA5 => 32, 0x5B => 64, 0x5C => 128, _ => 0,
    };

    public bool Any => _bits != 0;

    public Mod Mask
    {
        get
        {
            var mask = Mod.None;
            if ((_bits & 0x03) != 0) mask |= Mod.Shift;
            if ((_bits & 0x0C) != 0) mask |= Mod.Ctrl;
            if ((_bits & 0x30) != 0) mask |= Mod.Alt;
            if ((_bits & 0xC0) != 0) mask |= Mod.Win;
            return mask;
        }
    }

    public bool IsDown(int vk) => (_bits & Bit(vk)) != 0;

    public int[] HeldKeys() => [.. Keys.Where(IsDown)];

    public void Update(int vk, bool down)
    {
        int bit = Bit(vk);
        if (bit == 0) return;
        if (down) _bits |= bit; else _bits &= ~bit;
    }

    /// <summary>Clears keys we think are held but Windows says are up (a missed key-up, such as after a lock screen).</summary>
    public void Reconcile()
    {
        foreach (var vk in Keys)
            if (IsDown(vk) && (GetAsyncKeyState(vk) & 0x8000) == 0) _bits &= ~Bit(vk);
    }
}
