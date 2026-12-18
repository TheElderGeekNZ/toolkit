namespace Toolkit.Core;

public sealed record HttpResponseSnapshot(
    int StatusCode,
    string Body);