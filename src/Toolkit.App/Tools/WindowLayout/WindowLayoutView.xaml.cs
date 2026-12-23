using System.Windows.Controls;

namespace Toolkit.App.Tools.WindowLayout;

public partial class WindowLayoutView : UserControl
{
    public WindowLayoutView(WindowLayoutViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}