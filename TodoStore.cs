using System.Text;
using System.Text.RegularExpressions;

namespace AppKeys;

/// <summary>One line of the todo file. Dates are strings in the file's own format: Created and Completed are yyyy-MM-dd, Remind is yyyy-MM-ddTHH:mm local time.</summary>
internal sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public string? Created { get; set; }
    public string? Completed { get; set; }
    public string? Remind { get; set; }
    /// <summary>The reminder already notified; it never fires twice. Setting a new reminder clears it.</summary>
    public bool Reminded { get; set; }
}

/// <summary>Reads and writes the todo markdown file: "- [x] text ⏰ 2026-11-19T09:00 🔔 ➕ 2026-11-18 ✅ 2026-11-19". Lines before the first task (a title) are kept; other text between tasks is not.</summary>
internal static partial class TodoStore
{
    public const int MaxItems = 1000, MaxText = 500;
    private const string Alarm = "\u23F0", Added = "\u2795", Check = "\u2705", Bell = "\U0001F514", DefaultHeader = "# Todo\n\n";

    public static string DefaultPath { get; } = Path.Combine(ConfigStore.Directory, "todo.md");

    /// <summary>Path chosen in Settings; empty means the default.</summary>
    public static string Custom { get; set; } = "";

    public static string FilePath => string.IsNullOrWhiteSpace(Custom) ? DefaultPath : Environment.ExpandEnvironmentVariables(Custom.Trim());

    [GeneratedRegex(@"^\s*[-*] \[([ xX])\] (.*)$")]
    private static partial Regex TaskLine();
    [GeneratedRegex("\u23F0\\s*(\\d{4}-\\d\\d-\\d\\dT\\d\\d:\\d\\d)")]
    private static partial Regex AlarmTag();
    [GeneratedRegex("\u2795\\s*(\\d{4}-\\d\\d-\\d\\d)")]
    private static partial Regex AddedTag();
    [GeneratedRegex("\u2705\\s*(\\d{4}-\\d\\d-\\d\\d)")]
    private static partial Regex CheckTag();
    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    public static string ReadText() => File.Exists(FilePath) ? File.ReadAllText(FilePath) : "";

    public static List<TodoItem> Load() => Parse(ReadText());

    public static List<TodoItem> Parse(string text)
    {
        var items = new List<TodoItem>();
        foreach (var line in text.Split('\n'))
        {
            if (TaskLine().Match(line.TrimEnd('\r')) is not { Success: true } m) continue;
            var rest = m.Groups[2].Value;
            var item = new TodoItem
            {
                Done = m.Groups[1].Value != " ",
                Remind = Tag(AlarmTag(), ref rest),
                Created = Tag(AddedTag(), ref rest),
                Completed = Tag(CheckTag(), ref rest),
                Reminded = rest.Contains(Bell),
            };
            item.Text = Spaces().Replace(rest.Replace(Bell, ""), " ").Trim();
            items.Add(item);
        }
        return items;
    }

    private static string? Tag(Regex tag, ref string rest)
    {
        var m = tag.Match(rest);
        if (m.Success) rest = rest.Remove(m.Index, m.Length);
        return m.Success ? m.Groups[1].Value : null;
    }

    public static string Format(IEnumerable<TodoItem> items, string header)
    {
        var sb = new StringBuilder(header);
        foreach (var i in items)
        {
            sb.Append(i.Done ? "- [x] " : "- [ ] ").Append(i.Text);
            if (i.Remind is not null) sb.Append(' ').Append(Alarm).Append(' ').Append(i.Remind).Append(i.Reminded ? " " + Bell : "");
            if (i.Created is not null) sb.Append(' ').Append(Added).Append(' ').Append(i.Created);
            if (i.Completed is not null) sb.Append(' ').Append(Check).Append(' ').Append(i.Completed);
            sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Writes the list and returns the exact file text, so a watcher can tell its own write from an outside edit.</summary>
    public static string Save(IEnumerable<TodoItem> items)
    {
        var existing = ReadText();
        var first = FirstTaskIndex(existing);
        var header = existing.Length == 0 ? DefaultHeader : first < 0 ? existing : existing[..first];
        if (header.Length > 0 && !header.EndsWith('\n')) header += "\n";
        var text = Format(items, header);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, text, new UTF8Encoding(false));
        return text;
    }

    private static int FirstTaskIndex(string text)
    {
        var at = 0;
        foreach (var line in text.Split('\n'))
        {
            if (TaskLine().IsMatch(line.TrimEnd('\r'))) return at;
            at += line.Length + 1;
        }
        return -1;
    }

    /// <summary>Applies the limits to a list coming from the page and drops anything that is not a valid value.</summary>
    public static List<TodoItem> Clean(IEnumerable<TodoItem> items)
    {
        var clean = new List<TodoItem>();
        foreach (var i in items.Take(MaxItems))
        {
            var text = Spaces().Replace(i.Text.Replace('\r', ' ').Replace('\n', ' '), " ").Trim();
            if (text.Length == 0) continue;
            i.Text = text.Length > MaxText ? text[..MaxText] : text;
            i.Created = Valid(i.Created, "yyyy-MM-dd");
            i.Completed = i.Done ? Valid(i.Completed, "yyyy-MM-dd") : null;
            i.Remind = Valid(i.Remind, "yyyy-MM-ddTHH:mm");
            i.Reminded = i.Reminded && i.Remind is not null;
            clean.Add(i);
        }
        return clean;
    }

    private static string? Valid(string? value, string format) =>
        DateTime.TryParseExact(value, format, null, System.Globalization.DateTimeStyles.None, out _) ? value : null;
}
