using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Toolkit.App.Tools.Duplicates;

public partial class DuplicateFinderView : UserControl
{
    private readonly DuplicateFinderViewModel _model;

    public DuplicateFinderView(DuplicateFinderViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;
        _model.AddFolder(dialog.FolderName);
    }

    private void Remove_Click(object sender, RoutedEventArgs e) => _model.RemoveFolder();

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareDelete()))
            return;
        _model.Delete();
    }

    private void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareMerge()))
            return;
        _model.Merge();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareCopy()))
            return;
        var destination = Browse();
        if (destination is null)
            return;
        _model.CopyTo(destination);
    }

    private void Move_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareMove()))
            return;
        var destination = Browse();
        if (destination is null)
            return;
        _model.MoveTo(destination);
    }

    private bool Ask(string? question)
    {
        if (question is null)
            return false;
        var answer = MessageBox.Show(
            Window.GetWindow(this),
            question,
            "Duplicate Finder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        return answer == MessageBoxResult.Yes;
    }

    private string? Browse()
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return null;
        return dialog.FolderName;
    }
}
