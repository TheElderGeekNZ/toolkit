using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Timestamp;

public partial class TimestampView : UserControl
{
    private readonly TimestampViewModel _model;

    public TimestampView(TimestampViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void CopyUnixSeconds_Click(object sender, RoutedEventArgs e) => Copy(_model.UnixSeconds);

    private void CopyUnixMilliseconds_Click(object sender, RoutedEventArgs e) => Copy(_model.UnixMilliseconds);

    private void CopyUtc_Click(object sender, RoutedEventArgs e) => Copy(_model.IsoUtc);

    private void CopyLocal_Click(object sender, RoutedEventArgs e) => Copy(_model.IsoLocal);

    private void Copy(string text)
    {
        _model.SelectedCopyText = text;
        _model.CopyCommand.Execute(null);
    }
}
