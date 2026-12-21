namespace Toolkit.Core;

public sealed record DuplicateFile(string Path, string Name, long Size, string Hash);
