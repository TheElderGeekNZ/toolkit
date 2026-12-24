namespace Toolkit.Core;

public sealed record RegistryPath(string Hive, string SubKey)
{
    public string FullPath => SubKey.Length == 0 ? Hive : Hive + "\\" + SubKey;
}