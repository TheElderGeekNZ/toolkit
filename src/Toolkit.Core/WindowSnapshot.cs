namespace Toolkit.Core;

public sealed record WindowSnapshot(
    string ProcessName,
    string Title,
    int Left,
    int Top,
    int Width,
    int Height,
    bool Maximized,
    bool Minimized);