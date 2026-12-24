using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public partial class ScreenshotView : UserControl
{
    private readonly ScreenshotViewModel _model;
    private readonly List<ScreenshotPoint> _points = [];
    private bool _drawing;

    public ScreenshotView(ScreenshotViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    public void CaptureRegion() => _model.CaptureRegion();

    public void AcceptCapture(CapturedImage image) => _model.AcceptCapture(image);

    private void OnCanvasDown(object sender, MouseButtonEventArgs e)
    {
        if (_model.Preview is null)
            return;
        _drawing = true;
        _points.Clear();
        _points.Add(PointOf(e));
        CanvasImage.CaptureMouse();
    }

    private void OnCanvasMove(object sender, MouseEventArgs e)
    {
        if (!_drawing || _model.Tool != "Pen")
            return;
        _points.Add(PointOf(e));
    }

    private void OnCanvasUp(object sender, MouseButtonEventArgs e)
    {
        if (!_drawing)
            return;
        _drawing = false;
        CanvasImage.ReleaseMouseCapture();
        if (_model.Tool != "Pen")
            _points.Add(PointOf(e));
        _model.AddStroke(_points.ToArray());
        _points.Clear();
        if (_model.IsTextEntryPending)
            TextEntryBox.Focus();
    }

    private void OnTextKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            _model.CommitText();
        if (e.Key == Key.Escape)
            _model.CancelText();
    }

    private void OnViewPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !_model.IsTextEntryPending)
            return;
        _model.CancelText();
        e.Handled = true;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => _model.SaveStyle();

    private ScreenshotPoint PointOf(MouseEventArgs e)
    {
        var point = e.GetPosition(CanvasImage);
        return new ScreenshotPoint((int)Math.Round(point.X), (int)Math.Round(point.Y));
    }
}
