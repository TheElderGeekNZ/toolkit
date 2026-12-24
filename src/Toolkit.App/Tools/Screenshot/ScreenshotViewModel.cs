using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public sealed class ScreenshotViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IScreenCapture _capture;
    private CapturedImage? _image;
    private readonly List<ScreenshotMark> _marks = [];
    private BitmapSource? _preview;
    private string _tool = "Arrow";
    private string _color;
    private int _thickness;
    private string _pendingText = "";
    private ScreenshotPoint? _textOrigin;

    public ScreenshotViewModel(SettingsDocument settings, ISettingsStore store, IScreenCapture capture)
    {
        _settings = settings;
        _store = store;
        _capture = capture;
        var color = ScreenshotService.ParseColor(settings.ScreenshotColor);
        _color = color.Ok ? color.Value! : "Red";
        var thickness = ScreenshotService.ParseThickness(settings.ScreenshotThickness);
        _thickness = thickness.Ok ? thickness.Value : 4;
        RegionCommand = new RelayCommand(() => Capture(_capture.CaptureRegion), OnError);
        WindowCommand = new RelayCommand(() => Capture(_capture.CaptureWindow), OnError);
        FullScreenCommand = new RelayCommand(() => Capture(_capture.CaptureFullScreen), OnError);
        DoneCommand = new RelayCommand(Done, OnError);
        UndoCommand = new RelayCommand(Undo, OnError);
        ClearCommand = new RelayCommand(Clear, OnError);
        ArrowCommand = new RelayCommand(() => Tool = "Arrow", OnError);
        RectangleCommand = new RelayCommand(() => Tool = "Rectangle", OnError);
        PenCommand = new RelayCommand(() => Tool = "Pen", OnError);
        TextCommand = new RelayCommand(() => Tool = "Text", OnError);
        HighlightCommand = new RelayCommand(() => Tool = "Highlight", OnError);
        PixelateCommand = new RelayCommand(() => Tool = "Pixelate", OnError);
    }

    public BitmapSource? Preview { get => _preview; private set => Set(ref _preview, value); }
    public string Tool { get => _tool; private set => Set(ref _tool, value); }
    public string Color { get => _color; set => SetColor(value); }
    public int Thickness { get => _thickness; set => SetThickness(value); }
    public string ThicknessChoice
    {
        get => Thickness.ToString();
        set
        {
            if (int.TryParse(value, out var thickness))
                Thickness = thickness;
        }
    }
    public string PendingText { get => _pendingText; set => Set(ref _pendingText, value); }
    public bool IsTextEntryPending => _textOrigin is not null;
    public ICommand RegionCommand { get; }
    public ICommand WindowCommand { get; }
    public ICommand FullScreenCommand { get; }
    public ICommand DoneCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand ArrowCommand { get; }
    public ICommand RectangleCommand { get; }
    public ICommand PenCommand { get; }
    public ICommand TextCommand { get; }
    public ICommand HighlightCommand { get; }
    public ICommand PixelateCommand { get; }

    public void CaptureRegion() => Capture(_capture.CaptureRegion);

    public void AddStroke(IReadOnlyList<ScreenshotPoint> points)
    {
        if (_image is null || points.Count == 0)
            return;
        if (Tool == "Text")
        {
            _textOrigin = points[0];
            PendingText = "";
            return;
        }

        if (Tool == "Pixelate")
        {
            if (points.Count < 2)
                return;
            var region = ScreenshotService.ClampRegion(
                ScreenshotRenderer.RegionOf(new ScreenshotMark("Pixelate", Color, Thickness, points, "")),
                new ScreenshotRect(0, 0, _image.Width, _image.Height));
            if (region.Width < 2 || region.Height < 2)
                return;
        }

        _marks.Add(new ScreenshotMark(Tool, Color, Thickness, points, ""));
        RefreshPreview();
    }

    public void CommitText()
    {
        if (_image is null || _textOrigin is null)
            return;
        var origin = _textOrigin;
        var text = PendingText;
        _textOrigin = null;
        PendingText = "";
        if (text.Length == 0)
            return;
        _marks.Add(new ScreenshotMark("Text", Color, Thickness, [origin], text));
        RefreshPreview();
    }

    public void AcceptCapture(CapturedImage image)
    {
        _image = image;
        _marks.Clear();
        CancelText();
        RefreshPreview();
        Status = "";
    }

    public void CancelText()
    {
        _textOrigin = null;
        PendingText = "";
    }

    public void SaveStyle()
    {
        _settings.ScreenshotColor = Color;
        _settings.ScreenshotThickness = Thickness;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void Capture(Func<CoreResult<CapturedImage>> capture)
    {
        var result = capture();
        if (!result.Ok)
        {
            if (result.Error != "The capture was canceled.")
                Status = result.Error!;
            return;
        }

        AcceptCapture(result.Value!);
    }

    private void Undo()
    {
        var kept = ScreenshotService.Undo(_marks);
        _marks.Clear();
        _marks.AddRange(kept);
        RefreshPreview();
    }

    private void Clear()
    {
        _marks.Clear();
        RefreshPreview();
    }

    private void Done()
    {
        if (_image is null)
        {
            Status = "There is nothing to save.";
            return;
        }

        var flattened = ScreenshotRenderer.ToBitmap(_image, _marks);
        var copyFailed = false;
        var saveFailed = false;
        try
        {
            System.Windows.Clipboard.SetImage(flattened);
        }
        catch (Exception)
        {
            copyFailed = true;
        }

        try
        {
            var folder = Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures),
                "Screenshots");
            Directory.CreateDirectory(folder);
            var existing = Directory.GetFiles(folder).Select(Path.GetFileName).Where(name => name is not null).Cast<string>().ToArray();
            var path = Path.Combine(folder, ScreenshotService.FileName(DateTime.Now, existing));
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(flattened));
            using var stream = File.Create(path);
            encoder.Save(stream);
        }
        catch (Exception)
        {
            saveFailed = true;
        }

        if (copyFailed && saveFailed)
            Status = "The image could not be copied. The image could not be saved.";
        else if (copyFailed)
            Status = "The image could not be copied.";
        else if (saveFailed)
            Status = "The image could not be saved.";
        else
            Status = "Copied and saved.";
        Preview = flattened;
        _image = FromBitmap(flattened);
        _marks.Clear();
    }

    private void RefreshPreview()
    {
        if (_image is null)
        {
            Preview = null;
            return;
        }

        Preview = ScreenshotRenderer.ToBitmap(_image, _marks);
    }

    private void SetColor(string value)
    {
        if (value is null)
            return;
        var parsed = ScreenshotService.ParseColor(value);
        if (!parsed.Ok)
            return;
        Set(ref _color, parsed.Value!, nameof(Color));
    }

    private void SetThickness(int value)
    {
        var parsed = ScreenshotService.ParseThickness(value);
        if (!parsed.Ok)
            return;
        Set(ref _thickness, parsed.Value, nameof(Thickness));
    }

    private static CapturedImage FromBitmap(BitmapSource bitmap)
    {
        var converted = new FormatConvertedBitmap(bitmap, System.Windows.Media.PixelFormats.Bgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        return new CapturedImage(converted.PixelWidth, converted.PixelHeight, pixels);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
