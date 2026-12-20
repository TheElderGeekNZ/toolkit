using System.Windows.Controls;

namespace Toolkit.App.Tools.Ping;

public partial class PingView : UserControl
{
    public PingView(PingViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
