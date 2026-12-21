namespace Toolkit.Core;

public sealed class ClipboardItem
{
    public string Text { get; set; } = "";
    public bool Pinned { get; set; }
    public DateTimeOffset CopiedAt { get; set; }
}
