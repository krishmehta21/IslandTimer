using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;

namespace IslandDesk.Widgets.System;

public sealed partial class SystemView : UserControl
{
    private const int SparklineCapacity = 24;
    private readonly SystemMetricsProvider _metrics = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    private readonly Queue<double> _cpuHistory = new(SparklineCapacity);
    private readonly Queue<double> _memHistory = new(SparklineCapacity);
    private readonly Queue<double> _diskHistory = new(SparklineCapacity);
    private readonly Queue<double> _batteryHistory = new(SparklineCapacity);
    private SystemSnapshot? _latestSnapshot;

    public SystemView()
    {
        InitializeComponent();
        _timer.Tick += OnTimerTick;
        SizeChanged += (_, _) => UpdateProgressAndSparklines();
    }

    public void StartMonitoring()
    {
        RefreshMetrics();
        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
    }

    public void StopMonitoring()
    {
        _timer.Stop();
    }

    private void OnTimerTick(object? sender, object e)
    {
        RefreshMetrics();
    }

    private void RefreshMetrics()
    {
        var snap = _metrics.Sample();
        _latestSnapshot = snap;

        CpuPercentText.Text = $"{snap.CpuPercent:0}%";
        CpuSubText.Text = $"{snap.LogicalCores} logical cores";

        MemoryPercentText.Text = $"{snap.MemoryPercent:0}%";
        MemorySubText.Text = $"{snap.UsedMemoryGb:0.0} of {snap.TotalMemoryGb:0.0} GB";

        DiskHeaderText.Text = $"DISK ({snap.DriveName})";
        DiskPercentText.Text = $"{snap.DriveUsedPercent:0}%";
        DiskSubText.Text = $"{snap.DriveFreeGb:0} / {snap.DriveTotalGb:0} GB free";

        if (snap.HasBattery)
        {
            BatteryPercentText.Text = $"{snap.BatteryPercent}%";
            if (snap.BatteryCharging)
            {
                BatterySubText.Text = "Charging";
            }
            else if (snap.BatteryRemaining is { } rem)
            {
                BatterySubText.Text = $"{(int)rem.TotalHours}h {rem.Minutes}m left";
            }
            else
            {
                BatterySubText.Text = "On battery";
            }
        }
        else
        {
            BatteryPercentText.Text = "AC";
            BatterySubText.Text = "Desktop power";
        }

        HealthBadgeText.Text = $"{snap.HealthScore} / 100 · {snap.HealthLabel}";
        SummaryDriveText.Text = $"{snap.DriveName} {snap.DriveFreeGb:0} GB free";
        SummaryUptimeText.Text = SystemMetricsProvider.FormatUptime(snap.Uptime);
        SummaryNetworkText.Text = $"↓ {SystemMetricsProvider.FormatRate(snap.DownloadBytesPerSec)} · ↑ {SystemMetricsProvider.FormatRate(snap.UploadBytesPerSec)}";

        PushHistory(_cpuHistory, snap.CpuPercent);
        PushHistory(_memHistory, snap.MemoryPercent);
        PushHistory(_diskHistory, snap.DriveUsedPercent);
        PushHistory(_batteryHistory, snap.BatteryPercent);

        UpdateProgressAndSparklines();
    }

    private void UpdateProgressAndSparklines()
    {
        if (_latestSnapshot is not { } snap)
        {
            return;
        }

        SetProgress(CpuProgressFill, snap.CpuPercent);
        SetProgress(MemoryProgressFill, snap.MemoryPercent);
        SetProgress(DiskProgressFill, snap.DriveUsedPercent);
        SetProgress(BatteryProgressFill, snap.BatteryPercent);

        RenderSparkline(CpuSparkline, _cpuHistory);
        RenderSparkline(MemorySparkline, _memHistory);
        RenderSparkline(DiskSparkline, _diskHistory);
        RenderSparkline(BatterySparkline, _batteryHistory);
    }

    private static void PushHistory(Queue<double> queue, double value)
    {
        if (queue.Count >= SparklineCapacity)
        {
            queue.Dequeue();
        }

        queue.Enqueue(Math.Clamp(value, 0, 100));
    }

    private static void SetProgress(Border fill, double percent)
    {
        if (fill.Parent is FrameworkElement track && track.ActualWidth > 0)
        {
            fill.Width = track.ActualWidth * (Math.Clamp(percent, 0, 100) / 100.0);
        }
    }

    private static void RenderSparkline(Polyline line, Queue<double> history)
    {
        if (history.Count == 0)
        {
            return;
        }

        var width = line.ActualWidth > 0 ? line.ActualWidth : 140.0;
        var height = line.ActualHeight > 0 ? line.ActualHeight : 28.0;
        var points = new PointCollection();
        var count = history.Count;
        var i = 0;

        foreach (var val in history)
        {
            var x = count == 1 ? width : (i / (double)(count - 1)) * width;
            var y = height - (Math.Clamp(val, 0, 100) / 100.0) * (height - 4) - 2;
            points.Add(new Point(x, y));
            i++;
        }

        line.Points = points;
    }

    private void OnCopyInfoClick(object sender, RoutedEventArgs e)
    {
        if (_latestSnapshot is not { } snap)
        {
            return;
        }

        var summary =
            $"OS: {Environment.OSVersion.VersionString}\n" +
            $"CPU: {snap.CpuPercent:0}% ({snap.LogicalCores} logical cores)\n" +
            $"Memory: {snap.MemoryPercent:0}% ({snap.UsedMemoryGb:0.0} / {snap.TotalMemoryGb:0.0} GB)\n" +
            $"Disk ({snap.DriveName}): {snap.DriveUsedPercent:0}% used ({snap.DriveFreeGb:0} / {snap.DriveTotalGb:0} GB free)\n" +
            $"Battery: {(snap.HasBattery ? $"{snap.BatteryPercent}% ({(snap.BatteryCharging ? "Charging" : "On battery")})" : "AC / Desktop")}\n" +
            $"Uptime: {SystemMetricsProvider.FormatUptime(snap.Uptime)}\n" +
            $"Network: ↓ {SystemMetricsProvider.FormatRate(snap.DownloadBytesPerSec)} · ↑ {SystemMetricsProvider.FormatRate(snap.UploadBytesPerSec)}\n" +
            $"Health: {snap.HealthScore}/100 ({snap.HealthLabel})";

        var pkg = new DataPackage();
        pkg.SetText(summary);
        Clipboard.SetContent(pkg);

        CopyInfoButton.Content = "Copied!";
        var resetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        resetTimer.Tick += (_, _) =>
        {
            CopyInfoButton.Content = "Copy Info";
            resetTimer.Stop();
        };
        resetTimer.Start();
    }
}
