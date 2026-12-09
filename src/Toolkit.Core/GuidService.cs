namespace Toolkit.Core;

public static class GuidService
{
    public static string NewGuid() => Guid.NewGuid().ToString("D");
}
