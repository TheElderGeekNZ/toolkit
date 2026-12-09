using System.Windows.Controls;

namespace Toolkit.App.Tools.Subnet;

public partial class SubnetView : UserControl
{
    public SubnetView(SubnetViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
