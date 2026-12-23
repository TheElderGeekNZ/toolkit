namespace Toolkit.Core;

public sealed class WindowLayout
{
    public string Name { get; set; } = "";
    public List<SavedWindow> Windows { get; set; } = new();
}