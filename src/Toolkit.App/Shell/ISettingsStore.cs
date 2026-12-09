using Toolkit.Core;

namespace Toolkit.App.Shell;

public interface ISettingsStore
{
    SettingsDocument Current { get; }
    bool Save();
}
