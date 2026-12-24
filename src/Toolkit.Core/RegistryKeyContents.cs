namespace Toolkit.Core;

public sealed record RegistryKeyContents(
    string Path,
    IReadOnlyList<string> ChildNames,
    IReadOnlyList<RegistryValueRow> Values);