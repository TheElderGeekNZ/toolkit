using System.Text.Json;
using System.Text.Json.Serialization;

namespace Toolkit.Core;

public sealed class HistoryEntry
{
    public DateTimeOffset At { get; set; }
    public string Operation { get; set; } = "";
    public string InputPreview { get; set; } = "";
    public bool InputTruncated { get; set; }
    public Dictionary<string, string> Outputs { get; set; } = new();
    public bool OutputTruncated { get; set; }
}

public sealed class SettingsDocument
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public string LastToolId { get; set; } = "hash-encoding";
    public int IndentSize { get; set; } = 2;
    public string LastCidr { get; set; } = "";
    public string LastTimestamp { get; set; } = "";
    public string LastRegexPattern { get; set; } = "";
    public bool RegexIgnoreCase { get; set; }
    public bool RegexMultiline { get; set; }
    public bool RegexSingleline { get; set; }
    public string LastDnsName { get; set; } = "";
    public string LastRenameFolder { get; set; } = "";
    public string LastRenamePrefix { get; set; } = "";
    public string LastRenameSuffix { get; set; } = "";
    public string LastRenameNumber { get; set; } = "";
    public string LastDiskFolder { get; set; } = "";
    public string LastHttpUrl { get; set; } = "";
    public string LastScanHost { get; set; } = "";
    public string LastPingHost { get; set; } = "";
    public string LastProcessFilter { get; set; } = "";
    public string LastStartupFilter { get; set; } = "";
    public string LastConnectionFilter { get; set; } = "";
    public string LastRegistryPath { get; set; } = "";
    public string ScreenshotColor { get; set; } = "Red";
    public int ScreenshotThickness { get; set; } = 4;
    public List<string> ColorHistory { get; set; } = new();
    public List<WindowLayout> WindowLayouts { get; set; } = new();
    public List<ClipboardItem> PinnedClipboardItems { get; set; } = new();
    public List<Snippet> Snippets { get; set; } = new();
    public List<Note> Notes { get; set; } = new();
    public List<CodeSnippet> CodeSnippets { get; set; } = new();
    public List<string> DuplicateFolders { get; set; } = new();
    public List<HistoryEntry> History { get; set; } = new();

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static CoreResult<SettingsDocument> FromJson(string json)
    {
        try
        {
            var document = JsonSerializer.Deserialize<SettingsDocument>(json, Options);
            if (document is null)
                return CoreResult<SettingsDocument>.Fail("Settings JSON was empty.");

            if (string.IsNullOrWhiteSpace(document.LastToolId))
                document.LastToolId = "hash-encoding";
            document.IndentSize = document.IndentSize is 2 or 4 ? document.IndentSize : 2;
            document.LastCidr ??= "";
            document.LastTimestamp ??= "";
            document.LastRegexPattern ??= "";
            document.LastDnsName ??= "";
            document.LastRenameFolder ??= "";
            document.LastRenamePrefix ??= "";
            document.LastRenameSuffix ??= "";
            document.LastRenameNumber ??= "";
            document.LastDiskFolder ??= "";
            document.LastHttpUrl ??= "";
            document.LastScanHost ??= "";
            document.LastPingHost ??= "";
            document.LastProcessFilter ??= "";
            document.LastStartupFilter ??= "";
            document.LastConnectionFilter ??= "";
            document.LastRegistryPath ??= "";
            var color = ScreenshotService.ParseColor(document.ScreenshotColor ?? "");
            document.ScreenshotColor = color.Ok ? color.Value! : "Red";
            var thickness = ScreenshotService.ParseThickness(document.ScreenshotThickness);
            document.ScreenshotThickness = thickness.Ok ? thickness.Value : 4;
            document.ColorHistory ??= new List<string>();
            var colors = new List<string>();
            foreach (var entry in document.ColorHistory)
            {
                if (entry is null)
                    continue;
                var parsed = ColorService.Parse(entry);
                if (!parsed.Ok)
                    continue;
                var hex = parsed.Value!.Hex;
                if (!colors.Contains(hex))
                    colors.Add(hex);
                if (colors.Count == 20)
                    break;
            }
            document.ColorHistory = colors;
            document.WindowLayouts ??= new List<WindowLayout>();
            var layouts = new List<WindowLayout>();
            foreach (var layout in document.WindowLayouts)
            {
                if (layout is null)
                    continue;
                var name = (layout.Name ?? "").Trim();
                if (name.Length == 0)
                    continue;
                if (layouts.Exists(existing => string.Equals(existing.Name, name, StringComparison.OrdinalIgnoreCase)))
                    continue;
                layout.Windows ??= new List<SavedWindow>();
                var windows = new List<SavedWindow>();
                foreach (var window in layout.Windows)
                {
                    if (window is null)
                        continue;
                    var process = window.ProcessName ?? "";
                    var title = window.Title ?? "";
                    if (process.Trim().Length == 0 || title.Trim().Length == 0 || window.Width < 1 || window.Height < 1)
                        continue;
                    windows.Add(new SavedWindow
                    {
                        ProcessName = process,
                        Title = title,
                        Left = window.Left,
                        Top = window.Top,
                        Width = window.Width,
                        Height = window.Height
                    });
                }

                if (windows.Count == 0)
                    continue;
                layouts.Add(new WindowLayout { Name = name, Windows = windows });
            }

            document.WindowLayouts = layouts;
            document.PinnedClipboardItems ??= new List<ClipboardItem>();
            document.PinnedClipboardItems.RemoveAll(item => item is null);
            foreach (var item in document.PinnedClipboardItems)
                item.Text ??= "";
            document.Snippets ??= new List<Snippet>();
            document.Snippets.RemoveAll(snippet => snippet is null);
            foreach (var snippet in document.Snippets)
            {
                snippet.Shortcut ??= "";
                snippet.Expansion ??= "";
            }
            document.Notes ??= new List<Note>();
            document.Notes.RemoveAll(note => note is null);
            foreach (var note in document.Notes)
            {
                note.Title ??= "";
                note.Body ??= "";
            }
            document.CodeSnippets ??= new List<CodeSnippet>();
            document.CodeSnippets.RemoveAll(snippet => snippet is null);
            foreach (var snippet in document.CodeSnippets)
            {
                snippet.Title ??= "";
                snippet.Language ??= "";
                snippet.Body ??= "";
            }
            document.DuplicateFolders ??= new List<string>();
            document.DuplicateFolders.RemoveAll(folder => folder is null || folder.All(ch => ch == ' '));
            document.History ??= new List<HistoryEntry>();
            document.History.RemoveAll(entry => entry is null);
            foreach (var entry in document.History)
                entry.Outputs ??= new Dictionary<string, string>();
            return CoreResult<SettingsDocument>.Success(document);
        }
        catch (JsonException)
        {
            return CoreResult<SettingsDocument>.Fail("Settings JSON could not be read.");
        }
    }

    public void AddTextHistory(string operation, string text, IReadOnlyDictionary<string, string> outputs)
    {
        var preview = text.Length <= 80 ? text : text[..80];
        Add(operation, preview, text.Length > 80, outputs);
    }

    public void AddFileHistory(string operation, string path, IReadOnlyDictionary<string, string> outputs)
    {
        var preview = path.Length <= 1024 ? path : path[..1024];
        Add(operation, preview, path.Length > 1024, outputs);
    }

    private void Add(string operation, string preview, bool inputTruncated, IReadOnlyDictionary<string, string> outputs)
    {
        var stored = new Dictionary<string, string>();
        var outputTruncated = false;
        foreach (var pair in outputs)
        {
            if (pair.Value.Length <= 2000)
            {
                stored[pair.Key] = pair.Value;
            }
            else
            {
                stored[pair.Key] = pair.Value[..2000];
                outputTruncated = true;
            }
        }

        History.Insert(0, new HistoryEntry
        {
            At = DateTimeOffset.UtcNow,
            Operation = operation,
            InputPreview = preview,
            InputTruncated = inputTruncated,
            Outputs = stored,
            OutputTruncated = outputTruncated
        });
        while (History.Count > 20)
            History.RemoveAt(History.Count - 1);
    }
}
