using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Toolkit.App.Tools.Hash;

public partial class HashView : UserControl
{
    private readonly HashViewModel _model;

    public HashView(HashViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog();
        if (dialog.ShowDialog() != true)
            return;
        _model.FilePath = dialog.FileName;
    }

    private void CopyDigest_Click(object sender, RoutedEventArgs e)
    {
        _model.SelectedCopyText = (string?)((Button)sender).Tag;
        _model.CopyCommand.Execute(null);
    }

    private void CopyOutput_Click(object sender, RoutedEventArgs e)
    {
        _model.SelectedCopyText = _model.EncodeOutput;
        _model.CopyCommand.Execute(null);
    }

    private void CopyGuid_Click(object sender, RoutedEventArgs e)
    {
        _model.SelectedCopyText = _model.Guid;
        _model.CopyCommand.Execute(null);
    }
}
