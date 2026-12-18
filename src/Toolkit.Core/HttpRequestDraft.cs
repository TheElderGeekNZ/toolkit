namespace Toolkit.Core;

public sealed record HttpRequestDraft(
    string Url,
    HttpMethodKind Method,
    string? ContentType,
    string? Body);