using System.Text.Json;

namespace AppKeys;

/// <summary>Differs: the pad does not match the saved copy, for example after its controller was replaced. Failed: the last change did not reach the pad.</summary>
internal sealed record PadLayoutState(PadLayout? Layout, bool Saving = false, bool Differs = false, bool Failed = false);

/// <summary>
/// Keeps the connected pad's layout and a copy of it on this PC. The editor asks for changes from the UI thread; the pad service carries them out.
/// The pad is never overwritten without being asked, because it may have been changed in Vial on purpose.
/// </summary>
internal sealed class PadLayoutSync(string path)
{
    private readonly object _lock = new();
    private PadLayout? _saved, _pad, _target;
    private bool _loaded, _failed;

    /// <summary>Raised on any thread.</summary>
    public event Action? Changed, Requested;

    public bool Pending { get { lock (_lock) return _target is not null; } }

    public PadLayoutState State
    {
        get { lock (_lock) return new(_target ?? _pad, _target is not null, Differs, _failed); }
    }

    private bool Differs => _target is null && _pad is not null && _saved is not null && !_saved.SameCodes(_pad);

    /// <summary>Reads a pad that was just connected.</summary>
    public async Task Connect(IPadLink link, byte[] hello, string name)
    {
        var layout = await PadLayoutIo.Read(link, hello, name).ConfigureAwait(false);
        lock (_lock)
        {
            if (!_loaded) (_saved, _loaded) = (Load(), true);
            (_pad, _target, _failed) = (layout, null, false);
            if (layout is not null && (_saved is null || !_saved.SameShape(layout))) Save(layout);
        }
        Changed?.Invoke();
    }

    public void Disconnect()
    {
        lock (_lock) (_pad, _target, _failed) = (null, null, false);
        Changed?.Invoke();
    }

    public void Set(int slot, int code) => Request(pad => slot >= 0 && slot < pad.Codes.Length && !Differs ? pad.With(slot, code) : null);

    public void Restore() => Request(_ => _saved);

    public void Revert() => Request(pad => pad.Default());

    public void Apply(PadLayout layout) => Request(pad => layout.Valid && layout.SameShape(pad) ? pad with { Codes = layout.Codes } : null);

    /// <summary>Makes what is on the pad the saved copy.</summary>
    public void Keep()
    {
        lock (_lock) if (_pad is not null && _target is null) Save(_pad);
        Changed?.Invoke();
    }

    private void Request(Func<PadLayout, PadLayout?> change)
    {
        lock (_lock)
        {
            if ((_target ?? _pad) is not { } now || change(now) is not { } next) return;
            (_target, _failed) = (next, false);
        }
        Requested?.Invoke();
    }

    /// <summary>Writes the requested layout, then reads the pad back to be sure.</summary>
    public async Task Write(IPadLink link, byte[] hello)
    {
        PadLayout from, to;
        lock (_lock)
        {
            if (_pad is null || _target is null) return;
            (from, to) = (_pad, _target);
        }
        await PadLayoutIo.Write(link, from, to).ConfigureAwait(false);
        var now = await PadLayoutIo.Read(link, hello, to.Name).ConfigureAwait(false);
        lock (_lock)
        {
            _failed = now is null || !now.SameCodes(to);
            // A pad that stopped answering is read again when it reconnects.
            if (now is not null) _pad = now;
            if (!_failed) Save(to);
            // A change asked for during the write already includes this one.
            if (_failed || ReferenceEquals(_target, to)) _target = null;
        }
        Changed?.Invoke();
    }

    private PadLayout? Load()
    {
        try
        {
            return File.Exists(path) && JsonSerializer.Deserialize<PadLayout>(File.ReadAllText(path)) is { Valid: true } layout ? layout : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            CrashLog.Write($"pad layout copy unreadable: {ex.Message}");
            return null;
        }
    }

    private void Save(PadLayout layout)
    {
        if (_saved is not null && _saved.SameCodes(layout)) return;
        _saved = layout;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(layout));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CrashLog.Write($"pad layout copy not saved: {ex.Message}");
        }
    }
}
