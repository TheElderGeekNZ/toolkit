using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Toolkit.App.Tools.Disk;

public partial class DiskAnalyzerView : UserControl
{
    private readonly DiskAnalyzerViewModel _model;

    public DiskAnalyzerView(DiskAnalyzerViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;
        _model.ChooseFolder(dialog.FolderName);
    }
}
