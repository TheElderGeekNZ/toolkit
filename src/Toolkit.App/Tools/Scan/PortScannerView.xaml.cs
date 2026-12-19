using System.Windows.Controls;

namespace Toolkit.App.Tools.Scan;

public partial class PortScannerView : UserControl
{
    public PortScannerView(PortScannerViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
