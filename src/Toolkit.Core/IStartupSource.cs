namespace Toolkit.Core;

public interface IStartupSource
{
    CoreResult<IReadOnlyList<StartupEntry>> List();
    CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled);
}