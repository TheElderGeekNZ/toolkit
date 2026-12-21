using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Startup;

public partial class StartupView : UserControl
{
    public StartupView(StartupViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }

    private StartupViewModel Model => (StartupViewModel)DataContext;

    private void EnableStartup_Click(object sender, RoutedEventArgs e) => Model.EnableStartup();
    private void DisableStartup_Click(object sender, RoutedEventArgs e) => Model.DisableStartup();
    private void EnableService_Click(object sender, RoutedEventArgs e) => Model.EnableService();
    private void DisableService_Click(object sender, RoutedEventArgs e) => Model.DisableService();
}
