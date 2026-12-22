using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public sealed class ResourceViewModel : ViewModelBase
{
    public const double GraphWidth = 360;
    public const double GraphHeight = 72;

    private readonly IResourceProbe _probe;
    private readonly DispatcherTimer _timer;
    private ResourceCounters? _previous;
    private IReadOnlyList<ResourcePoint> _points = [];
    private int _busy;
    private int _generation;
    private string _cpuText = "";
    private string _memoryText = "";
    private string _diskText = "";
    private string _networkText = "";
    private PointCollection _cpuLine = new();
    private PointCollection _memoryLine = new();
    private PointCollection _diskLine = new();
    private PointCollection _networkLine = new();

    public ResourceViewModel(SettingsDocument settings, ISettingsStore store, IResourceProbe probe)
    {
        _ = settings;
        _ = store;
        _probe = probe;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Sample();
        Status = "Collecting.";
    }

    public string CpuText { get => _cpuText; private set => Set(ref _cpuText, value); }
    public string MemoryText { get => _memoryText; private set => Set(ref _memoryText, value); }
    public string DiskText { get => _diskText; private set => Set(ref _diskText, value); }
    public string NetworkText { get => _networkText; private set => Set(ref _networkText, value); }
    public PointCollection CpuLine { get => _cpuLine; private set => Set(ref _cpuLine, value); }
    public PointCollection MemoryLine { get => _memoryLine; private set => Set(ref _memoryLine, value); }
    public PointCollection DiskLine { get => _diskLine; private set => Set(ref _diskLine, value); }
    public PointCollection NetworkLine { get => _networkLine; private set => Set(ref _networkLine, value); }

    public void Start()
    {
        if (_timer.IsEnabled)
            return;
        Status = "Collecting.";
        Sample();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        Interlocked.Increment(ref _generation);
        Interlocked.Exchange(ref _busy, 0);
        _previous = null;
        _points = [];
        CpuText = "";
        MemoryText = "";
        DiskText = "";
        NetworkText = "";
        CpuLine = new PointCollection();
        MemoryLine = new PointCollection();
        DiskLine = new PointCollection();
        NetworkLine = new PointCollection();
        Status = "Collecting.";
    }

    private void Sample()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        var generation = _generation;
        Task.Run(() =>
        {
            CoreResult<ResourceCounters> read;
            try
            {
                read = _probe.Read();
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    if (generation != _generation)
                        return;
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            Post(() =>
            {
                if (generation != _generation)
                    return;
                Apply(read);
                Interlocked.Exchange(ref _busy, 0);
            });
        });
    }

    private void Apply(CoreResult<ResourceCounters> read)
    {
        if (!read.Ok || read.Value is null)
        {
            Status = read.Error ?? "The resource sample could not be read.";
            return;
        }

        if (_previous is null)
        {
            _previous = read.Value;
            Status = "Collecting.";
            return;
        }

        var update = ResourceHistory.Next(_previous, read.Value);
        if (!update.Ok)
        {
            Status = update.Error ?? "The resource sample could not be read.";
            return;
        }

        _previous = read.Value;
        if (update.Skip || update.Point is null)
            return;

        _points = ResourceHistory.Append(_points, update.Point);
        var point = update.Point;
        CpuText = Percent(point.CpuPercent);
        MemoryText = Percent(point.MemoryPercent);
        DiskText = Rate(point.DiskBytesPerSecond);
        NetworkText = Rate(point.NetworkBytesPerSecond);
        CpuLine = Line(_points.Select(item => item.CpuPercent).ToList(), 100);
        MemoryLine = Line(_points.Select(item => item.MemoryPercent).ToList(), 100);
        DiskLine = Line(_points.Select(item => item.DiskBytesPerSecond).ToList(), _points.Max(item => item.DiskBytesPerSecond));
        NetworkLine = Line(_points.Select(item => item.NetworkBytesPerSecond).ToList(), _points.Max(item => item.NetworkBytesPerSecond));
        Status = $"{_points.Count.ToString(CultureInfo.InvariantCulture)} samples.";
    }

    internal static string Percent(double value)
    {
        var rounded = Math.Round(value, 0, MidpointRounding.AwayFromZero);
        return rounded.ToString(CultureInfo.InvariantCulture) + "%";
    }

    internal static string Rate(double bytesPerSecond)
    {
        const double kilobyte = 1024;
        const double megabyte = 1024 * 1024;
        const double gigabyte = 1024d * 1024 * 1024;
        if (bytesPerSecond < kilobyte)
            return Math.Round(bytesPerSecond, 0, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture) + " B/s";
        if (bytesPerSecond < megabyte)
            return RoundOneDecimal(bytesPerSecond / kilobyte) + " KB/s";
        if (bytesPerSecond < gigabyte)
            return RoundOneDecimal(bytesPerSecond / megabyte) + " MB/s";
        return RoundOneDecimal(bytesPerSecond / gigabyte) + " GB/s";
    }

    private static string RoundOneDecimal(double value) =>
        Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture);

    internal static PointCollection Line(IReadOnlyList<double> values, double scaleMax)
    {
        var points = new PointCollection();
        var slot = GraphWidth / ResourceHistory.Capacity;
        for (var i = 0; i < values.Count && i < ResourceHistory.Capacity; i++)
        {
            double y = scaleMax <= 0
                ? GraphHeight
                : GraphHeight - (values[i] / scaleMax) * GraphHeight;
            if (y < 0)
                y = 0;
            if (y > GraphHeight)
                y = GraphHeight;
            points.Add(new Point(i * slot, y));
        }

        if (points.Count == 1)
            points.Add(new Point(slot, points[0].Y));
        return points;
    }

    private static void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }
}
