namespace Toolkit.Core;

public sealed record RegistryValueRow(
    string Name,
    string Kind,
    string Data,
    string Expanded);