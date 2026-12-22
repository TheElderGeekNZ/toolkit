namespace Toolkit.Core;

public sealed record ResourceUpdate(ResourcePoint? Point, string? Error)
{
    public bool Ok => Error is null;
    public bool Skip => Point is null && Error is null;
}