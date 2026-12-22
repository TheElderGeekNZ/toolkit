using System.Windows.Controls;

namespace Toolkit.App.Tools.Connections;

public partial class ConnectionView : UserControl
{
    private readonly ConnectionViewModel _model;

    public ConnectionView(ConnectionViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        Loaded += (_, _) => _model.Start();
        Unloaded += (_, _) => _model.Stop();
    }
}
