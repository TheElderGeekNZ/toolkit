using System.Windows.Controls;

namespace Toolkit.App.Tools.Clipboard;

public partial class ClipboardView : UserControl
{
    public ClipboardView(ClipboardViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
