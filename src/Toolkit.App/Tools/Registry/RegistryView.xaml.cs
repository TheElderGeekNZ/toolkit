using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Registry;

public partial class RegistryView : UserControl
{
    private readonly RegistryViewModel _model;

    public RegistryView(RegistryViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void OnExpanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TreeViewItem { DataContext: RegistryNode node })
            _model.ExpandNode(node);
    }

    private void OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is RegistryNode node)
            _model.SelectNode(node);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => _model.SavePath();
}
