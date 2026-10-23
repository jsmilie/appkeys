using System.Text.Json;

namespace AppKeys;

// Profile export and import: file dialogs and bridge messages. Logic lives in ExchangeFormat and ImportPlan.
internal sealed partial class EditorForm
{
    private ImportPlan? _pendingImport;
    private string _pendingFileName = "";

    private void ExportProfiles(string scope)
    {
        var config = ConfigStore.Load(out _);
        var name = scope switch
        {
            "all" => "AppKeys profiles",
            "global" => "AppKeys Global",
            _ => config.Profiles.FirstOrDefault(p => p.Id == scope)?.Name ?? "AppKeys profile",
        };
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string([.. name.Select(c => invalid.Contains(c) ? '_' : c)]).Trim();
        using var dialog = new SaveFileDialog
        {
            Filter = ExchangeFormat.DialogFilter,
            Title = "Export profiles",
            FileName = safe + ExchangeFormat.Extension,
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dialog.FileName, ExchangeFormat.Write(config, scope));
            Post(new { type = "exchangeDone", message = $"Exported to {Path.GetFileName(dialog.FileName)}" });
        }
        catch (Exception ex) when (ex is ExchangeException or IOException or UnauthorizedAccessException)
        {
            Post(new { type = "exchangeError", message = ex.Message });
        }
    }

    private void StartImport()
    {
        using var dialog = new OpenFileDialog { Filter = ExchangeFormat.DialogFilter, Title = "Import profiles" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var file = ExchangeFormat.Read(File.ReadAllText(dialog.FileName));
            _pendingImport = new ImportPlan(file, ConfigStore.Load(out _));
            _pendingFileName = Path.GetFileName(dialog.FileName);
            Post(new { type = "importPreview", file = _pendingFileName, items = _pendingImport.Items });
        }
        catch (Exception ex) when (ex is ExchangeException or IOException or UnauthorizedAccessException)
        {
            Post(new { type = "exchangeError", message = ex.Message });
        }
    }

    private void ApplyImport(IEnumerable<string> keys)
    {
        var plan = _pendingImport;
        _pendingImport = null;
        if (plan is null) return;
        var config = ConfigStore.Load(out _);
        ConfigStore.Backup();
        var applied = plan.Apply(config, keys);
        if (applied > 0) ConfigStore.Save(config);
        Post(new { type = "config", config = ConfigMapper.ToDto(config), processes = ExeCatalog.RunningProcesses() });
        Post(new
        {
            type = "exchangeDone",
            message = applied == 0 ? "Nothing imported." : $"Imported {applied} from {_pendingFileName}. Previous profiles saved to profiles.backup.json.",
        });
    }
}
