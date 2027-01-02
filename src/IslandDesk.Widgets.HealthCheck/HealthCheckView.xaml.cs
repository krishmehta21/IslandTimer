using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace IslandDesk.Widgets.HealthCheck;

public sealed partial class HealthCheckView : UserControl
{
    private const int MaxTempFilesToScan = 25000;

    private readonly DispatcherTimer _copyResetTimer = new() { Interval = TimeSpan.FromMilliseconds(1500) };

    private CancellationTokenSource? _tempScanCts;
    private int _currentScore = 100;
    private string _currentStatus = "Healthy";

    private double _ramPercent;
    private double _ramUsedGb;
    private double _ramTotalGb;
    private int _ramDeduction;

    private string _driveName = "C:";
    private double _driveFreeGb;
    private double _driveTotalGb;
    private int _driveDeduction;

    private TimeSpan _uptime;
    private int _uptimeDeduction;

    private bool _tempScanned;
    private bool _tempTruncated;
    private long _tempBytes;
    private int _tempFileCount;
    private int _tempDeduction;

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    public HealthCheckView()
    {
        InitializeComponent();
        _copyResetTimer.Tick += OnCopyResetTimerTick;
        SizeChanged += (_, _) => UpdateScoreBar();
        Unloaded += (_, _) => CancelPendingWork();
    }

    public void RefreshReport()
    {
        SampleCoreMetrics();
        RecomputeAndRender();
    }

    public void CancelPendingWork()
    {
        _copyResetTimer.Stop();
        var cts = Interlocked.Exchange(ref _tempScanCts, null);
        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            cts.Dispose();
        }
    }

    private void OnCopyResetTimerTick(object? sender, object e)
    {
        _copyResetTimer.Stop();
        CopySummaryButton.Content = "Copy Summary";
    }

    private void SampleCoreMetrics()
    {
        // RAM usage
        var mem = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (GlobalMemoryStatusEx(ref mem) && mem.TotalPhys > 0)
        {
            const double gb = 1024.0 * 1024.0 * 1024.0;
            _ramTotalGb = mem.TotalPhys / gb;
            _ramUsedGb = (mem.TotalPhys - mem.AvailPhys) / gb;
            _ramPercent = Math.Clamp((mem.TotalPhys - mem.AvailPhys) * 100.0 / mem.TotalPhys, 0, 100);
        }
        else
        {
            _ramTotalGb = 0;
            _ramUsedGb = 0;
            _ramPercent = 0;
        }

        _ramDeduction = _ramPercent switch
        {
            > 90 => 25,
            > 80 => 15,
            > 70 => 5,
            _ => 0
        };

        // System drive (C:)
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            _driveName = root.TrimEnd('\\');
            if (drive.IsReady && drive.TotalSize > 0)
            {
                const double gb = 1024.0 * 1024.0 * 1024.0;
                _driveFreeGb = drive.AvailableFreeSpace / gb;
                _driveTotalGb = drive.TotalSize / gb;
            }
            else
            {
                _driveFreeGb = 0;
                _driveTotalGb = 0;
            }
        }
        catch
        {
            _driveName = "C:";
            _driveFreeGb = 0;
            _driveTotalGb = 0;
        }

        _driveDeduction = _driveTotalGb <= 0 ? 0 : _driveFreeGb switch
        {
            < 10 => 30,
            < 25 => 20,
            < 50 => 10,
            _ => 0
        };

        // Uptime
        _uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        _uptimeDeduction = _uptime.TotalDays switch
        {
            >= 14 => 15,
            >= 7 => 10,
            >= 3 => 5,
            _ => 0
        };
    }

    private void RecomputeAndRender()
    {
        var totalDeductions = _ramDeduction + _driveDeduction + _uptimeDeduction + (_tempScanned ? _tempDeduction : 0);
        _currentScore = Math.Clamp(100 - totalDeductions, 0, 100);
        _currentStatus = _currentScore >= 85 ? "Healthy" : _currentScore >= 65 ? "Attention" : "Needs Action";

        ScoreText.Text = _currentScore.ToString();
        StatusLabelText.Text = _currentStatus;

        RamDetailText.Text = _ramTotalGb > 0
            ? $"{_ramPercent:0}% used ({_ramUsedGb:0.0} / {_ramTotalGb:0.0} GB)"
            : "Unavailable";
        RamDeductionText.Text = FormatDeduction(_ramDeduction);

        DriveTitleText.Text = $"System Drive ({_driveName})";
        DriveDetailText.Text = _driveTotalGb > 0
            ? $"{_driveFreeGb:0.0} GB free of {_driveTotalGb:0} GB"
            : "Unavailable";
        DriveDeductionText.Text = FormatDeduction(_driveDeduction);

        UptimeDetailText.Text = FormatUptime(_uptime);
        UptimeDeductionText.Text = FormatDeduction(_uptimeDeduction);

        if (_tempScanned)
        {
            var sizeStr = FormatBytes(_tempBytes);
            var suffix = _tempTruncated ? "+" : string.Empty;
            TempDetailText.Text = $"{sizeStr}{suffix} across {_tempFileCount:N0}{suffix} files (read-only)";
            TempDeductionText.Text = FormatDeduction(_tempDeduction);
        }
        else
        {
            TempDetailText.Text = "Read-only preview · not scanned yet";
            TempDeductionText.Text = "—";
        }

        UpdateScoreBar();
    }

    private void UpdateScoreBar()
    {
        if (ScoreTrack.ActualWidth > 2)
        {
            var innerWidth = ScoreTrack.ActualWidth - 2;
            ScoreFill.Width = Math.Max(0, innerWidth * (_currentScore / 100.0));
        }
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        RefreshReport();
    }

    private async void OnScanTempClick(object sender, RoutedEventArgs e)
    {
        CancelPendingWork();

        var cts = new CancellationTokenSource();
        _tempScanCts = cts;
        var token = cts.Token;

        ScanTempButton.IsEnabled = false;
        ScanTempButton.Content = "Scanning...";
        TempDetailText.Text = "Scanning %TEMP% (read-only)...";

        try
        {
            var tempPath = Path.GetTempPath();
            var result = await Task.Run(() => ScanTempDirectoryReadOnly(tempPath, token), token);

            if (token.IsCancellationRequested || !ReferenceEquals(_tempScanCts, cts))
            {
                return;
            }

            _tempScanned = true;
            _tempBytes = result.TotalBytes;
            _tempFileCount = result.FileCount;
            _tempTruncated = result.Truncated;

            const long mb = 1024L * 1024L;
            const long gb = mb * 1024L;
            _tempDeduction = _tempBytes switch
            {
                >= 5 * gb => 15,
                >= 2 * gb => 10,
                >= 500 * mb => 5,
                _ => 0
            };

            RecomputeAndRender();
        }
        catch (OperationCanceledException)
        {
            // Cancelled intentionally when refreshing or deactivating.
        }
        catch
        {
            if (ReferenceEquals(_tempScanCts, cts))
            {
                TempDetailText.Text = "Unable to scan %TEMP%";
            }
        }
        finally
        {
            if (ReferenceEquals(_tempScanCts, cts))
            {
                _tempScanCts = null;
                cts.Dispose();
                ScanTempButton.IsEnabled = true;
                ScanTempButton.Content = "Scan %TEMP%";
            }
        }
    }

    private static (long TotalBytes, int FileCount, bool Truncated) ScanTempDirectoryReadOnly(
        string rootPath,
        CancellationToken cancellationToken)
    {
        long totalBytes = 0;
        var fileCount = 0;
        var truncated = false;

        if (!Directory.Exists(rootPath))
        {
            return (0, 0, false);
        }

        var stack = new Stack<string>();
        stack.Push(rootPath);

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentDir = stack.Pop();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(currentDir);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var info = new FileInfo(file);
                    totalBytes += info.Length;
                    fileCount++;
                }
                catch
                {
                    // Skip inaccessible or concurrently removed files.
                }

                if (fileCount >= MaxTempFilesToScan)
                {
                    truncated = true;
                    return (totalBytes, fileCount, truncated);
                }
            }

            try
            {
                foreach (var subDir in Directory.EnumerateDirectories(currentDir))
                {
                    stack.Push(subDir);
                }
            }
            catch
            {
                // Skip inaccessible directories.
            }
        }

        return (totalBytes, fileCount, truncated);
    }

    private void OnCopySummaryClick(object sender, RoutedEventArgs e)
    {
        var tempLine = _tempScanned
            ? $"%TEMP% (read-only): {FormatBytes(_tempBytes)}{(_tempTruncated ? "+" : "")} ({_tempFileCount:N0} files) [{FormatDeduction(_tempDeduction)}]"
            : "%TEMP%: Not scanned";

        var summary =
            $"PC Health Score: {_currentScore}/100 ({_currentStatus})\n" +
            $"RAM: {_ramPercent:0}% used ({_ramUsedGb:0.0} / {_ramTotalGb:0.0} GB) [{FormatDeduction(_ramDeduction)}]\n" +
            $"Drive ({_driveName}): {_driveFreeGb:0.0} GB free of {_driveTotalGb:0} GB [{FormatDeduction(_driveDeduction)}]\n" +
            $"Uptime: {FormatUptime(_uptime)} [{FormatDeduction(_uptimeDeduction)}]\n" +
            tempLine;

        try
        {
            var package = new DataPackage();
            package.SetText(summary);
            Clipboard.SetContent(package);
            CopySummaryButton.Content = "Copied!";
        }
        catch
        {
            CopySummaryButton.Content = "Copy failed";
        }

        _copyResetTimer.Stop();
        _copyResetTimer.Start();
    }

    private static string FormatDeduction(int deduction) => deduction <= 0 ? "OK" : $"-{deduction}";

    private static string FormatUptime(TimeSpan uptime)
    {
        if (uptime.TotalDays >= 1)
        {
            return $"{uptime.TotalDays:0.0} days ({uptime.Hours}h {uptime.Minutes}m)";
        }

        return $"{uptime.Hours}h {uptime.Minutes}m";
    }

    private static string FormatBytes(long bytes)
    {
        const double kb = 1024.0;
        const double mb = kb * 1024.0;
        const double gb = mb * 1024.0;

        if (bytes >= gb) return $"{bytes / gb:0.00} GB";
        if (bytes >= mb) return $"{bytes / mb:0.0} MB";
        if (bytes >= kb) return $"{bytes / kb:0} KB";
        return $"{bytes} B";
    }
}
