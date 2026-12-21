namespace Toolkit.Core;

public sealed record ProcessEntry(
    string Name,
    int Pid,
    long WorkingSetBytes);
