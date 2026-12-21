namespace Toolkit.Core;

public sealed record StartupEntry(
    string Name,
    string Place,
    string Command,
    bool Enabled,
    string ApprovedPath = "");