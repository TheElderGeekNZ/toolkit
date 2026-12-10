using System.Windows.Controls;

namespace Toolkit.App.Tools.Dns;

public partial class DnsView : UserControl
{
    public DnsView(DnsViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
