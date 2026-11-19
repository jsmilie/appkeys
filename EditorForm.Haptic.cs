using System.Text.Json;

namespace AppKeys;

internal sealed partial class EditorForm
{
    /// <summary>Settings haptic test bench: waveform (-1 for none) and intensity 0-100.</summary>
    public event Action<int, int>? HapticRequested;

    private void HandleHaptic(JsonElement root) =>
        HapticRequested?.Invoke(
            Math.Clamp(root.GetProperty("waveform").GetInt32(), -1, MacroTypes.MaxWaveform),
            Math.Clamp(root.GetProperty("level").GetInt32(), 0, 100));
}
