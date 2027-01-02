namespace IslandDesk.Core.Settings;

public enum IslandSize
{
    Compact,
    Normal,
    Large
}

public enum IslandPosition
{
    TopCenter,
    TopLeft,
    TopRight,
    BottomCenter,
    LeftSide,
    RightSide
}

public enum MotionLevel
{
    Off,
    Calm,
    Normal,
    Lively
}

public enum WallpaperMode
{
    SolidGray,
    OledBlack,
    AuroraSilk,
    CloudDrift,
    GradientWaves,
    StarParticles,
    CustomImage,
    CustomVideo
}

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public IslandSettings Island { get; set; } = new();
    public ThemeSettings Theme { get; set; } = new();
    public WallpaperSettings Wallpaper { get; set; } = new();
    public GeneralSettings General { get; set; } = new();
    public DockSettings Dock { get; set; } = new();
    public TopBarSettings TopBar { get; set; } = new();
    public List<string> WidgetOrder { get; set; } = ["now-playing", "notes-tasks", "calculator", "timer", "weather", "calendar", "system"];
    public List<PinnedWindowState> PinnedWindows { get; set; } = [];
    public Dictionary<string, Dictionary<string, string?>> WidgetSettings { get; set; } = new();
}

public sealed class IslandSettings
{
    public IslandSize Size { get; set; } = IslandSize.Normal;
    public IslandPosition Position { get; set; } = IslandPosition.TopCenter;
    public bool HideTaskbar { get; set; } = false;
    public bool StepAsideOnFullscreen { get; set; } = true;
    public List<string> ReadingsOrder { get; set; } = ["now-playing", "battery", "volume", "clock"];
    public int MaxVisibleReadings { get; set; } = 4;
}

public sealed class ThemeSettings
{
    public string ThemeId { get; set; } = "dark-glass";
    public string AccentHex { get; set; } = "#B89BE6";
    public MotionLevel Motion { get; set; } = MotionLevel.Normal;
    public bool EnableShadows { get; set; } = true;
}

public sealed class WallpaperSettings
{
    public WallpaperMode Mode { get; set; } = WallpaperMode.AuroraSilk;
    public string CustomImagePath { get; set; } = "";
    public string CustomVideoPath { get; set; } = "";
    public bool EnablePixelShift { get; set; } = true;
    public double DimAmount { get; set; } = 0.0;
    public double BlurAmount { get; set; } = 0.0;
    public double TintStrength { get; set; } = 0.25;
    public double AmbientIntensity { get; set; } = 0.85;
}

public sealed class GeneralSettings
{
    public bool StartWithWindows { get; set; } = false;
    public bool ExcludeFromCapture { get; set; } = false;
}

public sealed class DockSettings
{
    public bool Enabled { get; set; } = false;
    public string Edge { get; set; } = "Bottom";
    public int IconSize { get; set; } = 44;
    public double Magnification { get; set; } = 1.35;
    public bool SmartHide { get; set; } = true;
    public List<string> PinnedAppPaths { get; set; } = [];
}

public sealed class TopBarSettings
{
    public bool Enabled { get; set; } = false;
    public bool ShowAppMenu { get; set; } = true;
    public bool ShowClock { get; set; } = true;
    public bool ShowBattery { get; set; } = true;
    public bool ShowVolume { get; set; } = true;
    public bool ShowNetwork { get; set; } = true;
    public List<string> SegmentOrder { get; set; } = ["menu", "island", "clock", "battery", "volume", "network"];
}

public sealed class PinnedWindowState
{
    public string WidgetId { get; set; } = "";
    public string MonitorId { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 360;
    public double Height { get; set; } = 420;
    public bool AlwaysOnTop { get; set; } = true;
    public bool IsCollapsed { get; set; } = false;
    public double ScaleFactor { get; set; } = 1.0;
    public bool IsTucked { get; set; } = false;
    public int TuckSide { get; set; } = 0;
}

public interface ISettingsService
{
    AppSettings Current { get; }
    Task LoadAsync(CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
    Task UpdateAsync(Action<AppSettings> mutate, CancellationToken ct = default);
    Task ResetToDefaultsAsync(CancellationToken ct = default);
    Task ExportAsync(string filePath, CancellationToken ct = default);
    Task ImportAsync(string filePath, CancellationToken ct = default);
}
