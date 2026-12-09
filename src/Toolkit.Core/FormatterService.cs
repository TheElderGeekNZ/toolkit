namespace Toolkit.Core;

public enum DocumentFormat
{
    Json,
    Xml,
    Yaml
}

public static class FormatterService
{
    public static CoreResult<string> Format(string source, DocumentFormat format, int indentSize)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to format.");
        if (format != DocumentFormat.Json)
            return CoreResult<string>.Fail("Unknown format.");
        return JsonFormatter.Format(source, indentSize);
    }

    public static CoreResult<string> Minify(string source, DocumentFormat format)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to format.");
        if (format != DocumentFormat.Json)
            return CoreResult<string>.Fail("Unknown format.");
        return JsonFormatter.Minify(source);
    }

    public static CoreResult<bool> Validate(string source, DocumentFormat format)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<bool>.Fail("Nothing to validate.");
        if (format != DocumentFormat.Json)
            return CoreResult<bool>.Fail("Unknown format.");
        return JsonFormatter.Validate(source);
    }

    public static CoreResult<string> Convert(string source, DocumentFormat from, DocumentFormat to, int indentSize)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to convert.");
        if (from != DocumentFormat.Json || to != DocumentFormat.Json)
            return CoreResult<string>.Fail("Unknown format.");
        return JsonFormatter.Format(source, indentSize);
    }
}
