namespace Toolkit.Core;

public sealed record ScreenshotMark(
    string Kind,
    string Color,
    int Thickness,
    IReadOnlyList<ScreenshotPoint> Points,
    string Text);