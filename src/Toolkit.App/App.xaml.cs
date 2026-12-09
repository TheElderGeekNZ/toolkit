using System.Windows;
using Toolkit.App.Shell;

namespace Toolkit.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var store = SettingsStore.Load();
        var window = new MainWindow(store);
        window.Show();
    }
}
