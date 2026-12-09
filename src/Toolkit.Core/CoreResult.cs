namespace Toolkit.Core;

public sealed record CoreResult<T>(T? Value, string? Error, int? Line = null, int? Column = null)
{
    public bool Ok => Error is null;

    public static CoreResult<T> Success(T value) => new(value, null);

    public static CoreResult<T> Fail(string error, int? line = null, int? column = null) =>
        new(default, error, line, column);
}
