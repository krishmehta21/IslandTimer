using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;

namespace IslandDesk.Widgets.Network;

public sealed partial class NetworkView : UserControl
{
    private const int SparklineCapacity = 24;
    private const string PingTarget = "1.1.1.1";
    private const int PingTimeoutMs = 1500;

    private readonly DispatcherTimer _sampleTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _copyResetTimer = new() { Interval = TimeSpan.FromMilliseconds(1500) };

    private readonly Queue<double> _downHistory = new(SparklineCapacity);
    private readonly Queue<double> _upHistory = new(SparklineCapacity);

    private long _prevBytesReceived;
    private long _prevBytesSent;
    private DateTimeOffset _prevSampleTime;
    private bool _hasBaseline;
    private bool _isPinging;

    private string _currentIpv4 = string.Empty;
    private string _currentGateway = string.Empty;
    private string _currentDns = string.Empty;

    public NetworkView()
    {
        InitializeComponent();
        _sampleTimer.Tick += OnSampleTimerTick;
        _copyResetTimer.Tick += OnCopyResetTimerTick;
        SizeChanged += (_, _) => RenderSparklines();
        Unloaded += (_, _) => StopMonitoring();
    }

    public void StartMonitoring()
    {
        _hasBaseline = false;
        SampleAndRender();
        if (!_sampleTimer.IsEnabled)
        {
            _sampleTimer.Start();
        }
    }

    public void StopMonitoring()
    {
        _sampleTimer.Stop();
        _copyResetTimer.Stop();
        _hasBaseline = false;
    }

    private void OnSampleTimerTick(object? sender, object e)
    {
        SampleAndRender();
    }

    private void OnCopyResetTimerTick(object? sender, object e)
    {
        _copyResetTimer.Stop();
        CopyFeedbackText.Visibility = Visibility.Collapsed;
    }

    private void SampleAndRender()
    {
        long totalRecv = 0;
        long totalSent = 0;
        var activeCount = 0;
        string? primaryAdapter = null;
        string? primaryIpv4 = null;
        string? primaryGateway = null;
        string? primaryDns = null;

        try
        {
            var interfaces = NetworkInterface.GetAllNetworkInterfaces();
            foreach (var nic in interfaces)
            {
                try
                {
                    if (nic.OperationalStatus != OperationalStatus.Up ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }

                    var stats = nic.GetIPStatistics();
                    totalRecv += stats.BytesReceived;
                    totalSent += stats.BytesSent;
                    activeCount++;

                    var props = nic.GetIPProperties();
                    var ipv4 = props.UnicastAddresses
                        .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
                    var gw = props.GatewayAddresses
                        .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork &&
                                             !g.Address.Equals(global::System.Net.IPAddress.Any))?.Address.ToString();
                    var dnsList = props.DnsAddresses
                        .Where(d => d.AddressFamily == AddressFamily.InterNetwork)
                        .Select(d => d.ToString())
                        .Distinct()
                        .Take(2)
                        .ToArray();

                    var isBetterCandidate = primaryAdapter is null || (string.IsNullOrEmpty(primaryGateway) && !string.IsNullOrEmpty(gw));
                    if (isBetterCandidate && !string.IsNullOrEmpty(ipv4))
                    {
                        primaryAdapter = nic.Name;
                        primaryIpv4 = ipv4;
                        primaryGateway = gw;
                        primaryDns = dnsList.Length > 0 ? string.Join(", ", dnsList) : null;
                    }
                }
                catch
                {
                    // Skip virtual or transient adapters that fail IP/stat queries.
                }
            }
        }
        catch
        {
            AdapterNameText.Text = "Adapter unavailable";
            StatusBadgeText.Text = "Error";
            return;
        }

        if (activeCount == 0)
        {
            AdapterNameText.Text = "No active connection";
            StatusBadgeText.Text = "Offline";
            _currentIpv4 = string.Empty;
            _currentGateway = string.Empty;
            _currentDns = string.Empty;
        }
        else
        {
            AdapterNameText.Text = primaryAdapter ?? "Connected adapter";
            StatusBadgeText.Text = activeCount == 1 ? "Connected" : $"{activeCount} active";
            _currentIpv4 = primaryIpv4 ?? string.Empty;
            _currentGateway = primaryGateway ?? string.Empty;
            _currentDns = primaryDns ?? string.Empty;
        }

        Ipv4Text.Text = string.IsNullOrEmpty(_currentIpv4) ? "—" : _currentIpv4;
        GatewayText.Text = string.IsNullOrEmpty(_currentGateway) ? "—" : _currentGateway;
        DnsText.Text = string.IsNullOrEmpty(_currentDns) ? "—" : _currentDns;

        CopyIpv4Button.IsEnabled = !string.IsNullOrEmpty(_currentIpv4);
        CopyGatewayButton.IsEnabled = !string.IsNullOrEmpty(_currentGateway);
        CopyDnsButton.IsEnabled = !string.IsNullOrEmpty(_currentDns);

        var now = DateTimeOffset.UtcNow;
        double downBps = 0;
        double upBps = 0;

        if (_hasBaseline)
        {
            var elapsed = (now - _prevSampleTime).TotalSeconds;
            if (elapsed > 0.05)
            {
                var recvDelta = Math.Max(0, totalRecv - _prevBytesReceived);
                var sentDelta = Math.Max(0, totalSent - _prevBytesSent);
                downBps = recvDelta / elapsed;
                upBps = sentDelta / elapsed;
            }
        }
        else
        {
            _hasBaseline = true;
        }

        _prevBytesReceived = totalRecv;
        _prevBytesSent = totalSent;
        _prevSampleTime = now;

        var (downVal, downUnit) = FormatRateParts(downBps);
        var (upVal, upUnit) = FormatRateParts(upBps);

        DownloadValueText.Text = downVal;
        DownloadUnitText.Text = downUnit;
        UploadValueText.Text = upVal;
        UploadUnitText.Text = upUnit;

        PushHistory(_downHistory, downBps);
        PushHistory(_upHistory, upBps);
        RenderSparklines();
    }

    private void RenderSparklines()
    {
        var maxScale = 64.0 * 1024.0;
        foreach (var v in _downHistory)
        {
            if (v > maxScale) maxScale = v;
        }
        foreach (var v in _upHistory)
        {
            if (v > maxScale) maxScale = v;
        }

        RenderSparkline(DownloadSparkline, _downHistory, maxScale);
        RenderSparkline(UploadSparkline, _upHistory, maxScale);
    }

    private static void PushHistory(Queue<double> queue, double value)
    {
        if (queue.Count >= SparklineCapacity)
        {
            queue.Dequeue();
        }

        queue.Enqueue(Math.Max(0, value));
    }

    private static void RenderSparkline(Polyline line, Queue<double> history, double maxValue)
    {
        if (history.Count == 0 || maxValue <= 0)
        {
            return;
        }

        var width = line.ActualWidth > 0 ? line.ActualWidth : 120.0;
        var height = line.ActualHeight > 0 ? line.ActualHeight : 24.0;
        var points = new PointCollection();
        var count = history.Count;
        var index = 0;

        foreach (var value in history)
        {
            var normalized = Math.Clamp(value / maxValue, 0, 1);
            var x = count == 1 ? width : (index / (double)(count - 1)) * width;
            var y = height - normalized * (height - 4) - 2;
            points.Add(new Point(x, y));
            index++;
        }

        line.Points = points;
    }

    private static (string Value, string Unit) FormatRateParts(double bytesPerSec)
    {
        const double kb = 1024.0;
        const double mb = kb * 1024.0;

        if (bytesPerSec >= mb)
        {
            return ($"{bytesPerSec / mb:0.0}", "MB/s");
        }

        return ($"{bytesPerSec / kb:0}", "KB/s");
    }

    private void OnCopyIpv4Click(object sender, RoutedEventArgs e) => CopyAddress(_currentIpv4, "IPv4 copied");
    private void OnCopyGatewayClick(object sender, RoutedEventArgs e) => CopyAddress(_currentGateway, "Gateway copied");
    private void OnCopyDnsClick(object sender, RoutedEventArgs e) => CopyAddress(_currentDns, "DNS copied");

    private void CopyAddress(string value, string label)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        try
        {
            var package = new DataPackage();
            package.SetText(value);
            Clipboard.SetContent(package);

            CopyFeedbackText.Text = label;
            CopyFeedbackText.Visibility = Visibility.Visible;
            _copyResetTimer.Stop();
            _copyResetTimer.Start();
        }
        catch
        {
            CopyFeedbackText.Text = "Copy failed";
            CopyFeedbackText.Visibility = Visibility.Visible;
            _copyResetTimer.Stop();
            _copyResetTimer.Start();
        }
    }

    private async void OnPingClick(object sender, RoutedEventArgs e)
    {
        if (_isPinging)
        {
            return;
        }

        _isPinging = true;
        PingButton.IsEnabled = false;
        PingResultText.Text = "Pinging...";

        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(PingTarget, PingTimeoutMs);
            PingResultText.Text = reply.Status == IPStatus.Success
                ? $"{reply.RoundtripTime} ms · {reply.Address}"
                : $"Failed: {reply.Status}";
        }
        catch (PingException)
        {
            PingResultText.Text = "Unreachable";
        }
        catch
        {
            PingResultText.Text = "Ping error";
        }
        finally
        {
            _isPinging = false;
            PingButton.IsEnabled = true;
        }
    }
}
