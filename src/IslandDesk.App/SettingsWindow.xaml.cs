using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Platform.Windows;
using IslandDesk.Theming;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace IslandDesk.App;

public sealed partial class SettingsWindow : Window
{
    private readonly ISettingsService _settingsService;
    private readonly TaskbarService _taskbarService;
    private readonly StartupService _startupService;
    private readonly WindowInteropService _windowInterop;
    private readonly GlassBackdropHelper _backdrop = new();
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;

    private bool _loading;
    private bool _isDragging;
    private WindowHelper.PointInt32Native _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public SettingsWindow(
        ISettingsService settingsService,
        TaskbarService taskbarService,
        StartupService startupService,
        WindowInteropService windowInterop,
        IEventBus eventBus)
    {
        _settingsService = settingsService;
        _taskbarService = taskbarService;
        _startupService = startupService;
        _windowInterop = windowInterop;

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.StripWin32Frame(_hwnd);

        var settings = _settingsService.Current;
        // Rely on semantic IslandSurfaceBrush instead of DesktopAcrylicController,
        // which crashes secondary WinUI 3 HWNDs on Windows 11 24H2 (CoreMessagingXP).

        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: true,
            toolWindow: false,
            noActivate: false,
            excludeFromCapture: settings.General.ExcludeFromCapture);

        CenterOnPrimaryMonitor(840, 660);

        eventBus.Subscribe<ThemeChangedEvent>(evt => DispatcherQueue.TryEnqueue(() =>
        {
            ApplyElementTheme(evt.Theme.ThemeId);
        }));

        Closed += (_, _) => _backdrop.Dispose();

        ApplyElementTheme(settings.Theme.ThemeId);
        LoadFromSettings();
    }

    public void BringToFront()
    {
        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: true,
            toolWindow: false,
            noActivate: false,
            excludeFromCapture: _settingsService.Current.General.ExcludeFromCapture);
        _appWindow.Show();
        Activate();
    }

    private void ApplyElementTheme(string? themeId)
    {
        if (Content is FrameworkElement fe)
        {
            fe.RequestedTheme = string.Equals(themeId, "light-glass", StringComparison.OrdinalIgnoreCase)
                ? ElementTheme.Light
                : ElementTheme.Dark;
        }
    }

    private void CenterOnPrimaryMonitor(int widthDip, int heightDip)
    {
        var width = WindowHelper.ScaleDip(_hwnd, widthDip);
        var height = WindowHelper.ScaleDip(_hwnd, heightDip);
        var monitors = _windowInterop.GetAllMonitors();
        var mon = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        width = Math.Min(width, Math.Max(320, mon.Width - 32));
        height = Math.Min(height, Math.Max(320, mon.Height - 48));
        var x = mon.Left + (mon.Width - width) / 2;
        var y = mon.Top + (mon.Height - height) / 2;
        _appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, 20);
    }

    private void LoadFromSettings()
    {
        _loading = true;
        var s = _settingsService.Current;

        SelectComboByTag(SizeCombo, s.Island.Size.ToString());
        SelectComboByTag(PositionCombo, s.Island.Position.ToString());
        SelectComboByTag(MotionCombo, s.Theme.Motion.ToString());
        SelectComboByTag(ThemeCombo, s.Theme.ThemeId);
        SelectComboByTag(WallpaperModeCombo, s.Wallpaper.Mode.ToString());

        HideTaskbarToggle.IsOn = s.Island.HideTaskbar;
        FullscreenToggle.IsOn = s.Island.StepAsideOnFullscreen;
        CustomWallpaperPathBox.Text = s.Wallpaper.CustomImagePath ?? string.Empty;
        CustomWallpaperRow.Visibility = s.Wallpaper.Mode == WallpaperMode.CustomImage ? Visibility.Visible : Visibility.Collapsed;
        CustomVideoRow.Visibility = s.Wallpaper.Mode == WallpaperMode.CustomVideo ? Visibility.Visible : Visibility.Collapsed;
        CustomVideoPathBox.Text = s.Wallpaper.CustomVideoPath ?? string.Empty;
        BlurSlider.Value = Math.Round(Math.Clamp(s.Wallpaper.BlurAmount, 0.0, 1.0) * 100);
        BlurValueText.Text = $"{(int)BlurSlider.Value}%";
        TintSlider.Value = Math.Round(Math.Clamp(s.Wallpaper.TintStrength, 0.0, 0.85) * 100);
        TintValueText.Text = $"{(int)TintSlider.Value}%";
        AmbientSlider.Value = Math.Round(Math.Clamp(s.Wallpaper.AmbientIntensity, 0.0, 1.0) * 100);
        AmbientValueText.Text = $"{(int)AmbientSlider.Value}%";
        DimSlider.Value = Math.Round(Math.Clamp(s.Wallpaper.DimAmount, 0.0, 0.90) * 100);
        DimValueText.Text = $"{(int)DimSlider.Value}%";
        PixelShiftToggle.IsOn = s.Wallpaper.EnablePixelShift;
        StartWithWindowsToggle.IsOn = _startupService.IsEnabled() || s.General.StartWithWindows;
        ExcludeCaptureToggle.IsOn = s.General.ExcludeFromCapture;
        _loading = false;
    }

    private static void SelectComboByTag(ComboBox combo, string tag)
    {
        foreach (var item in combo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }
    }

    private async void SizeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || SizeCombo.SelectedItem is not ComboBoxItem item) return;
        if (Enum.TryParse<IslandSize>(item.Tag?.ToString(), out var size))
        {
            await _settingsService.UpdateAsync(s => s.Island.Size = size);
        }
    }

    private async void PositionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PositionCombo.SelectedItem is not ComboBoxItem item) return;
        if (Enum.TryParse<IslandPosition>(item.Tag?.ToString(), out var pos))
        {
            await _settingsService.UpdateAsync(s => s.Island.Position = pos);
        }
    }

    private async void MotionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MotionCombo.SelectedItem is not ComboBoxItem item) return;
        if (Enum.TryParse<MotionLevel>(item.Tag?.ToString(), out var motion))
        {
            await _settingsService.UpdateAsync(s => s.Theme.Motion = motion);
        }
    }

    private async void WallpaperModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || WallpaperModeCombo.SelectedItem is not ComboBoxItem item) return;
        if (Enum.TryParse<WallpaperMode>(item.Tag?.ToString(), out var mode))
        {
            CustomWallpaperRow.Visibility = mode == WallpaperMode.CustomImage ? Visibility.Visible : Visibility.Collapsed;
            CustomVideoRow.Visibility = mode == WallpaperMode.CustomVideo ? Visibility.Visible : Visibility.Collapsed;
            await _settingsService.UpdateAsync(s => s.Wallpaper.Mode = mode);
            if (mode == WallpaperMode.CustomVideo &&
                (string.IsNullOrWhiteSpace(_settingsService.Current.Wallpaper.CustomVideoPath) ||
                 !File.Exists(_settingsService.Current.Wallpaper.CustomVideoPath)))
            {
                ShowStatus("Video file missing — falling back to Aurora Silk until a valid video is selected.");
            }
        }
    }

    private async void LookCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LookCombo.SelectedItem is not ComboBoxItem item) return;
        var lookId = item.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(lookId)) return;
        var look = IslandDesk.Core.Theming.LookCatalog.GetById(lookId);
        if (look is null) return;
        await _settingsService.UpdateAsync(s =>
        {
            var theme = IslandDesk.Core.Theming.LookCatalog.ToThemeSettings(look);
            s.Theme.ThemeId = theme.ThemeId;
            s.Theme.AccentHex = theme.AccentHex;
            s.Theme.Motion = theme.Motion;
            s.Wallpaper.Mode = look.WallpaperModeHint;
        });
        LoadFromSettings();
        ShowStatus($"Applied look: {look.Name}");
    }

    private async void BrowseWallpaper_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary
        };
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");
        picker.FileTypeFilter.Add(".bmp");
        InitializeWithWindow.Initialize(picker, _hwnd);

        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        CustomWallpaperPathBox.Text = file.Path;
        await _settingsService.UpdateAsync(s =>
        {
            s.Wallpaper.Mode = WallpaperMode.CustomImage;
            s.Wallpaper.CustomImagePath = file.Path;
        });
        ShowStatus($"Wallpaper set to {file.Name}");
    }

    private async void CustomWallpaperPathBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var path = CustomWallpaperPathBox.Text?.Trim() ?? string.Empty;
        await _settingsService.UpdateAsync(s => s.Wallpaper.CustomImagePath = path);
    }

    private async void BrowseVideoWallpaper_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.VideosLibrary
        };
        picker.FileTypeFilter.Add(".mp4");
        picker.FileTypeFilter.Add(".webm");
        picker.FileTypeFilter.Add(".mov");
        picker.FileTypeFilter.Add(".wmv");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);

        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        CustomVideoPathBox.Text = file.Path;
        await _settingsService.UpdateAsync(s =>
        {
            s.Wallpaper.Mode = WallpaperMode.CustomVideo;
            s.Wallpaper.CustomVideoPath = file.Path;
        });
        ShowStatus($"Video wallpaper set to {file.Name}");
    }

    private async void CustomVideoPathBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var path = CustomVideoPathBox.Text?.Trim() ?? string.Empty;
        await _settingsService.UpdateAsync(s => s.Wallpaper.CustomVideoPath = path);
        if (!string.IsNullOrWhiteSpace(path) && !File.Exists(path))
        {
            ShowStatus("Video file not found — wallpaper will fall back to Aurora Silk.");
        }
    }

    private async void BlurSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loading || BlurValueText is null) return;
        var pct = (int)Math.Round(e.NewValue);
        BlurValueText.Text = $"{pct}%";
        await _settingsService.UpdateAsync(s => s.Wallpaper.BlurAmount = pct / 100.0);
    }

    private async void TintSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loading || TintValueText is null) return;
        var pct = (int)Math.Round(e.NewValue);
        TintValueText.Text = $"{pct}%";
        await _settingsService.UpdateAsync(s => s.Wallpaper.TintStrength = pct / 100.0);
    }

    private async void AmbientSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loading || AmbientValueText is null) return;
        var pct = (int)Math.Round(e.NewValue);
        AmbientValueText.Text = $"{pct}%";
        await _settingsService.UpdateAsync(s => s.Wallpaper.AmbientIntensity = pct / 100.0);
    }

    private async void DimSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loading || DimValueText is null) return;
        var pct = (int)Math.Round(e.NewValue);
        DimValueText.Text = $"{pct}%";
        await _settingsService.UpdateAsync(s => s.Wallpaper.DimAmount = pct / 100.0);
    }

    private void NavCategory_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string category) return;

        IslandSection.Visibility = category is "All" or "Island" ? Visibility.Visible : Visibility.Collapsed;
        AppearanceSection.Visibility = category is "All" or "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        WallpaperSection.Visibility = category is "All" or "Wallpaper" ? Visibility.Visible : Visibility.Collapsed;
        GeneralSection.Visibility = category is "All" or "General" ? Visibility.Visible : Visibility.Collapsed;

        (SectionTitleText.Text, SectionSubtitleText.Text) = category switch
        {
            "Island" => ("Dynamic Island", "Pill size, screen placement, and fullscreen behavior."),
            "Appearance" => ("Appearance", "Base glass material, accent color, and spring motion."),
            "Wallpaper" => ("Live Wallpaper", "Animated shader modes, custom media, and overlays."),
            "General" => ("General & Backup", "Startup behavior, capture privacy, and JSON backup."),
            _ => ("All Settings", "Customize your Dynamic Island, glass aesthetics, and live wallpaper.")
        };

        var activeBg = Application.Current.Resources.TryGetValue("IslandCardBrush", out var cardObj) ? cardObj as Microsoft.UI.Xaml.Media.Brush : null;
        var activeBorder = Application.Current.Resources.TryGetValue("IslandBorderBrush", out var borderObj) ? borderObj as Microsoft.UI.Xaml.Media.Brush : null;
        var transparent = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);

        foreach (var nav in new[] { NavAllButton, NavIslandButton, NavAppearanceButton, NavWallpaperButton, NavGeneralButton })
        {
            var isActive = string.Equals(nav.Tag?.ToString(), category, StringComparison.Ordinal);
            nav.Background = isActive && activeBg is not null ? activeBg : transparent;
            nav.BorderBrush = isActive && activeBorder is not null ? activeBorder : transparent;
        }
    }

    private void SettingsSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var q = SettingsSearchBox.Text?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrEmpty(q))
        {
            IslandSection.Visibility = Visibility.Visible;
            AppearanceSection.Visibility = Visibility.Visible;
            WallpaperSection.Visibility = Visibility.Visible;
            GeneralSection.Visibility = Visibility.Visible;
            return;
        }

        IslandSection.Visibility = "dynamic island pill size screen position taskbar fullscreen".Contains(q) ? Visibility.Visible : Visibility.Collapsed;
        AppearanceSection.Visibility = "appearance theme material accent color motion spring".Contains(q) ? Visibility.Visible : Visibility.Collapsed;
        WallpaperSection.Visibility = "live wallpaper aurora cloud wave star video image look blur tint ambient dim oled pixel".Contains(q) ? Visibility.Visible : Visibility.Collapsed;
        GeneralSection.Visibility = "general backup startup windows screen capture export import reset".Contains(q) ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void PixelShiftToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var enabled = PixelShiftToggle.IsOn;
        await _settingsService.UpdateAsync(s => s.Wallpaper.EnablePixelShift = enabled);
    }

    private async void HideTaskbarToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var hide = HideTaskbarToggle.IsOn;
        await _settingsService.UpdateAsync(s => s.Island.HideTaskbar = hide);
        _taskbarService.SetTaskbarVisible(!hide);
    }

    private async void FullscreenToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var val = FullscreenToggle.IsOn;
        await _settingsService.UpdateAsync(s => s.Island.StepAsideOnFullscreen = val);
    }

    private async void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeCombo.SelectedItem is not ComboBoxItem item) return;
        var themeId = item.Tag?.ToString() ?? "dark-glass";
        await _settingsService.UpdateAsync(s => s.Theme.ThemeId = themeId);
    }

    private static string ResolveBackdropTint(string? themeId)
    {
        _ = themeId;
        return "#1F1A2E";
    }

    private async void AccentPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string hex)
        {
            await _settingsService.UpdateAsync(s => s.Theme.AccentHex = hex);
            ShowStatus($"Accent updated to {hex}");
        }
    }

    private async void StartWithWindowsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var enabled = StartWithWindowsToggle.IsOn;
        _startupService.SetEnabled(enabled);
        await _settingsService.UpdateAsync(s => s.General.StartWithWindows = enabled);
    }

    private async void ExcludeCaptureToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var val = ExcludeCaptureToggle.IsOn;
        await _settingsService.UpdateAsync(s => s.General.ExcludeFromCapture = val);
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = "islanddesk-settings"
        };
        picker.FileTypeChoices.Add("JSON", [".json"]);
        InitializeWithWindow.Initialize(picker, _hwnd);

        var file = await picker.PickSaveFileAsync();
        if (file is null) return;

        await _settingsService.ExportAsync(file.Path);
        ShowStatus($"Exported settings to {file.Name}");
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add(".json");
        InitializeWithWindow.Initialize(picker, _hwnd);

        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        await _settingsService.ImportAsync(file.Path);
        LoadFromSettings();
        _taskbarService.SetTaskbarVisible(!_settingsService.Current.Island.HideTaskbar);
        ShowStatus($"Imported settings from {file.Name}");
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        await _settingsService.ResetToDefaultsAsync();
        LoadFromSettings();
        _taskbarService.SetTaskbarVisible(true);
        _startupService.SetEnabled(false);
        ShowStatus("Settings reset to defaults (notes & tasks preserved).");
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusText.Visibility = Visibility.Visible;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Header_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is UIElement el && WindowHelper.GetCursorPos(out var pt))
        {
            _isDragging = true;
            _dragStartCursor = pt;
            _dragStartWindowPos = _appWindow.Position;
            el.CapturePointer(e.Pointer);
        }
    }

    private void Header_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || !WindowHelper.GetCursorPos(out var pt)) return;
        var dx = pt.X - _dragStartCursor.X;
        var dy = pt.Y - _dragStartCursor.Y;
        _appWindow.Move(new PointInt32(_dragStartWindowPos.X + dx, _dragStartWindowPos.Y + dy));
    }

    private void Header_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (sender is UIElement el) el.ReleasePointerCapture(e.Pointer);
    }
}
