using System.Windows.Controls;

namespace Toolkit.App.Tools.Process;

public partial class ProcessView : UserControl
{
    public ProcessView(ProcessViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
