using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Environment;

public partial class EnvironmentView : UserControl
{
    private readonly EnvironmentViewModel _model;

    public EnvironmentView(EnvironmentViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var name = _model.RememberedName;
        if (string.IsNullOrEmpty(name))
        {
            _model.Delete();
            return;
        }

        var answer = MessageBox.Show(
            Window.GetWindow(this),
            $"Delete {name}?",
            "Environment Variables",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}
