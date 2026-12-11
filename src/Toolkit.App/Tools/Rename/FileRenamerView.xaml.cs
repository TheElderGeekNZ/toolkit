using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Toolkit.App.Tools.Rename;

public partial class FileRenamerView : UserControl
{
    private readonly FileRenamerViewModel _model;

    public FileRenamerView(FileRenamerViewModel model)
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

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        var question = _model.PrepareRename();
        if (question is null)
            return;

        var answer = MessageBox.Show(
            Window.GetWindow(this),
            question,
            "File Renamer",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Rename();
    }
}