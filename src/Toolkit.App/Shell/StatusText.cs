using Toolkit.Core;

namespace Toolkit.App.Shell;

public static class StatusText
{
    public static string From<T>(CoreResult<T> result, string success)
    {
        if (result.Ok)
            return success;
        if (result.Line is int line && result.Column is int column)
            return $"{result.Error} (line {line}, column {column})";
        return result.Error ?? "";
    }
}
