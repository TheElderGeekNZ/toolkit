using System.Windows.Controls;

namespace Toolkit.App.Tools.Resources;

public partial class ResourceView : UserControl
{
    private readonly ResourceViewModel _model;

    public ResourceView(ResourceViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        Loaded += (_, _) => _model.Start();
        Unloaded += (_, _) => _model.Stop();
    }
}
