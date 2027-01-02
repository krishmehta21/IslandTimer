using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Widgets;
using IslandDesk.Platform.Windows;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.System;

namespace IslandDesk.App;

public enum LauncherItemKind
{
    Widget,
    Action,
    SystemApp
}

public sealed class LauncherItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public required string IconGlyph { get; init; }
    public required string CategoryLabel { get; init; }
    public required string HintLabel { get; init; }
    public required string[] Keywords { get; init; }
    public required LauncherItemKind Kind { get; init; }
    public string? WidgetId { get; init; }
    public Action? Execute { get; init; }
}

public sealed partial class LauncherWindow : Window
{
    private const byte RestingAlpha = 244;
    private const int WindowWidthDip = 640;
    private const int WindowHeightDip = 464;
    private const int CornerRadiusDip = 20;

    private readonly IWidgetRegistry _registry;
    private readonly ISettingsService _settingsService;
    private readonly IEventBus _eventBus;
    private readonly WindowInteropService _windowInterop;
    private readonly AppShellController _shell;
    private readonly OutsideClickWatcher _outsideClickWatcher = new();
    private readonly ObservableCollection<LauncherItem> _items = [];
    private readonly List<LauncherItem> _builtInActions;
    private readonly IDisposable _themeSubscription;
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;

    private string? _lastMathResult;
    private bool _isVisible;

    public LauncherWindow(
        IWidgetRegistry registry,
        ISettingsService settingsService,
        IEventBus eventBus,
        WindowInteropService windowInterop,
        AppShellController shell)
    {
        _registry = registry;
        _settingsService = settingsService;
        _eventBus = eventBus;
        _windowInterop = windowInterop;
        _shell = shell;

        _builtInActions = BuildQuickActions();

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.StripWin32Frame(_hwnd);
        WindowHelper.SetWindowAlpha(_hwnd, RestingAlpha);

        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: true,
            toolWindow: true,
            noActivate: false,
            excludeFromCapture: _settingsService.Current.General.ExcludeFromCapture);

        PositionOnPrimaryMonitor();

        ResultsList.ItemsSource = _items;

        _themeSubscription = _eventBus.Subscribe<ThemeChangedEvent>(evt =>
            DispatcherQueue.TryEnqueue(() => ApplyElementTheme(evt.Theme.ThemeId)));

        _outsideClickWatcher.OutsideClicked += OnOutsideClicked;

        Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated && _isVisible)
            {
                WindowHelper.StripWin32Frame(_hwnd);
                WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, CornerRadiusDip);
                AttachOutsideClickWatcher();
            }
        };

        Closed += (_, _) =>
        {
            _isVisible = false;
            _outsideClickWatcher.OutsideClicked -= OnOutsideClicked;
            _outsideClickWatcher.Dispose();
            _themeSubscription.Dispose();
        };

        ApplyElementTheme(_settingsService.Current.Theme.ThemeId);
        RefreshResults(null);
    }

    public void ToggleLauncher()
    {
        if (_isVisible && Visible)
        {
            HideLauncher();
        }
        else
        {
            ShowLauncher();
        }
    }

    public void ShowLauncher()
    {
        _isVisible = true;
        PositionOnPrimaryMonitor();
        _appWindow.Show(true);
        WindowHelper.StripWin32Frame(_hwnd);
        WindowHelper.SetWindowAlpha(_hwnd, RestingAlpha);
        WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, CornerRadiusDip);

        SearchInput.Text = string.Empty;
        RefreshResults(null);
        AttachOutsideClickWatcher();

        WindowHelper.AnimateEntrance(RootBorder, _settingsService.Current.Theme.Motion, fromScale: 0.96f, fromOffsetY: -10f);

        DispatcherQueue.TryEnqueue(() =>
        {
            SearchInput.Focus(FocusState.Programmatic);
            SearchInput.SelectAll();
        });
    }

    public void HideLauncher()
    {
        if (!_isVisible && !Visible) return;
        _isVisible = false;
        _outsideClickWatcher.Stop();
        _appWindow.Hide();
        ProcessOptimizer.TrimWorkingSet();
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

    private void PositionOnPrimaryMonitor()
    {
        var width = WindowHelper.ScaleDip(_hwnd, WindowWidthDip);
        var height = WindowHelper.ScaleDip(_hwnd, WindowHeightDip);
        var monitors = _windowInterop.GetAllMonitors();
        var mon = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);

        width = Math.Min(width, Math.Max(360, mon.Width - 48));
        height = Math.Min(height, Math.Max(300, mon.Height - 64));

        var x = mon.Left + (mon.Width - width) / 2;
        var y = mon.Top + Math.Max(48, (int)(mon.Height * 0.22));
        y = Math.Min(y, Math.Max(mon.Top, mon.Top + mon.Height - height - 32));

        _appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, CornerRadiusDip);
    }

    private void AttachOutsideClickWatcher()
    {
        _outsideClickWatcher.Start(() =>
        {
            var pos = _appWindow.Position;
            var size = _appWindow.Size;
            return new OutsideClickWatcher.ScreenRect(pos.X, pos.Y, pos.X + size.Width, pos.Y + size.Height);
        });
    }

    private void OnOutsideClicked()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isVisible)
            {
                HideLauncher();
            }
        });
    }

    private List<LauncherItem> BuildQuickActions()
    {
        return
        [
            new LauncherItem
            {
                Id = "action-settings",
                Title = "Settings",
                Subtitle = "Appearance, island, wallpaper, and backup",
                IconGlyph = "\uE713",
                CategoryLabel = "Action",
                HintLabel = "↵",
                Keywords = ["settings", "preferences", "theme", "config", "options"],
                Kind = LauncherItemKind.Action,
                Execute = () => _shell.ShowSettings()
            },
            new LauncherItem
            {
                Id = "action-hub",
                Title = "Open Hub",
                Subtitle = "Open the Tessera widget hub",
                IconGlyph = "\uE80F",
                CategoryLabel = "Action",
                HintLabel = "↵",
                Keywords = ["hub", "home", "widgets", "dashboard"],
                Kind = LauncherItemKind.Action,
                Execute = () => _shell.ShowHub()
            },
            new LauncherItem
            {
                Id = "action-toggle-island",
                Title = "Toggle Island",
                Subtitle = "Show or hide the top dynamic pill",
                IconGlyph = "\uE8A7",
                CategoryLabel = "Action",
                HintLabel = "↵",
                Keywords = ["island", "pill", "toggle", "hide", "show"],
                Kind = LauncherItemKind.Action,
                Execute = () => _shell.ToggleIsland()
            },
            new LauncherItem
            {
                Id = "action-toggle-taskbar",
                Title = "Toggle Taskbar",
                Subtitle = "Show or hide the Windows taskbar",
                IconGlyph = "\uE75B",
                CategoryLabel = "Action",
                HintLabel = "↵",
                Keywords = ["taskbar", "toggle", "hide", "show", "windows"],
                Kind = LauncherItemKind.Action,
                Execute = () => _ = ToggleTaskbarSafeAsync()
            },
            new LauncherItem
            {
                Id = "app-terminal",
                Title = "Terminal",
                Subtitle = "Launch Windows Terminal (cmd fallback)",
                IconGlyph = "\uE756",
                CategoryLabel = "App",
                HintLabel = "↵",
                Keywords = ["terminal", "wt", "powershell", "cmd", "shell", "console"],
                Kind = LauncherItemKind.SystemApp,
                Execute = () => LaunchProcessWithFallback("wt.exe", "cmd.exe")
            },
            new LauncherItem
            {
                Id = "app-notepad",
                Title = "Notepad",
                Subtitle = "Launch Windows Notepad",
                IconGlyph = "\uE70B",
                CategoryLabel = "App",
                HintLabel = "↵",
                Keywords = ["notepad", "text", "editor", "note"],
                Kind = LauncherItemKind.SystemApp,
                Execute = () => LaunchProcess("notepad.exe")
            },
            new LauncherItem
            {
                Id = "app-explorer",
                Title = "File Explorer",
                Subtitle = "Open Windows File Explorer",
                IconGlyph = "\uE8B7",
                CategoryLabel = "App",
                HintLabel = "↵",
                Keywords = ["file", "explorer", "folder", "files"],
                Kind = LauncherItemKind.SystemApp,
                Execute = () => LaunchProcess("explorer.exe")
            },
            new LauncherItem
            {
                Id = "app-calculator",
                Title = "Calculator",
                Subtitle = "Open Windows Calculator",
                IconGlyph = "\uE8EF",
                CategoryLabel = "App",
                HintLabel = "↵",
                Keywords = ["calculator", "calc", "windows calculator", "math"],
                Kind = LauncherItemKind.SystemApp,
                Execute = () => LaunchProcess("calc.exe")
            }
        ];
    }

    private async Task ToggleTaskbarSafeAsync()
    {
        try
        {
            await _shell.ToggleTaskbarAsync();
        }
        catch
        {
            // Keep launcher resilient if taskbar API fails.
        }
    }

    private static void LaunchProcess(string fileName)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore missing executable errors.
        }
    }

    private static void LaunchProcessWithFallback(string primary, string fallback)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = primary,
                UseShellExecute = true
            });
        }
        catch
        {
            LaunchProcess(fallback);
        }
    }

    private void RefreshResults(string? query)
    {
        var trimmed = query?.Trim() ?? string.Empty;
        ClearButton.Visibility = string.IsNullOrEmpty(trimmed) ? Visibility.Collapsed : Visibility.Visible;

        // Inline arithmetic evaluation
        if (SafeArithmeticEvaluator.TryEvaluate(trimmed, out var mathResult))
        {
            _lastMathResult = mathResult;
            MathExpressionText.Text = trimmed;
            MathValueText.Text = $"= {mathResult}";
            MathHintText.Text = "Enter to copy";
            MathResultButton.Visibility = Visibility.Visible;
        }
        else
        {
            _lastMathResult = null;
            MathResultButton.Visibility = Visibility.Collapsed;
        }

        _items.Clear();

        var widgets = _registry.Search(trimmed);
        foreach (var w in widgets)
        {
            _items.Add(new LauncherItem
            {
                Id = $"widget-{w.Id}",
                Title = w.Title,
                Subtitle = w.SearchKeywords.Length > 0
                    ? string.Join(" · ", w.SearchKeywords.Take(3))
                    : $"Open {w.Title} widget",
                IconGlyph = w.IconGlyph,
                CategoryLabel = "Widget",
                HintLabel = "Hub",
                Keywords = w.SearchKeywords,
                Kind = LauncherItemKind.Widget,
                WidgetId = w.Id
            });
        }

        foreach (var action in _builtInActions)
        {
            if (MatchesQuery(action, trimmed))
            {
                _items.Add(action);
            }
        }

        if (_items.Count > 0)
        {
            ResultsList.Visibility = Visibility.Visible;
            EmptyStatePanel.Visibility = Visibility.Collapsed;
            ResultsList.SelectedIndex = 0;
        }
        else
        {
            ResultsList.Visibility = Visibility.Collapsed;
            EmptyStatePanel.Visibility = _lastMathResult is null ? Visibility.Visible : Visibility.Collapsed;
        }

        var count = _items.Count + (_lastMathResult is not null ? 1 : 0);
        CountText.Text = count == 1 ? "1 result" : $"{count} results";
    }

    private static bool MatchesQuery(LauncherItem item, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        return item.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.CategoryLabel.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Keywords.Any(k => k.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void SearchInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshResults(SearchInput.Text);
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        SearchInput.Text = string.Empty;
        SearchInput.Focus(FocusState.Programmatic);
    }

    private void RootBorder_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                HideLauncher();
                break;

            case VirtualKey.Down:
                if (_items.Count > 0)
                {
                    e.Handled = true;
                    var next = (ResultsList.SelectedIndex + 1) % _items.Count;
                    ResultsList.SelectedIndex = next;
                    ResultsList.ScrollIntoView(_items[next]);
                }
                break;

            case VirtualKey.Up:
                if (_items.Count > 0)
                {
                    e.Handled = true;
                    var prev = ResultsList.SelectedIndex <= 0
                        ? _items.Count - 1
                        : ResultsList.SelectedIndex - 1;
                    ResultsList.SelectedIndex = prev;
                    ResultsList.ScrollIntoView(_items[prev]);
                }
                break;

            case VirtualKey.Enter:
                e.Handled = true;
                if (_lastMathResult is not null && _items.Count == 0)
                {
                    CopyMathResultAndClose();
                }
                else if (ResultsList.SelectedItem is LauncherItem selected)
                {
                    ExecuteItem(selected);
                }
                else if (_lastMathResult is not null)
                {
                    CopyMathResultAndClose();
                }
                break;
        }
    }

    private void ResultsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is LauncherItem item)
        {
            ExecuteItem(item);
        }
    }

    private void MathResultButton_Click(object sender, RoutedEventArgs e)
    {
        CopyMathResultAndClose();
    }

    private void CopyMathResultAndClose()
    {
        if (string.IsNullOrEmpty(_lastMathResult)) return;
        try
        {
            var package = new DataPackage();
            package.SetText(_lastMathResult);
            Clipboard.SetContent(package);
            MathHintText.Text = "Copied";
        }
        catch
        {
            // Clipboard unavailable.
        }
        HideLauncher();
    }

    private void ExecuteItem(LauncherItem item)
    {
        HideLauncher();

        if (item.Kind == LauncherItemKind.Widget && !string.IsNullOrWhiteSpace(item.WidgetId))
        {
            _eventBus.Publish(new NavigateWidgetEvent(item.WidgetId));
            return;
        }

        item.Execute?.Invoke();
    }

    private static class SafeArithmeticEvaluator
    {
        public static bool TryEvaluate(string input, out string formatted)
        {
            formatted = string.Empty;
            if (string.IsNullOrWhiteSpace(input)) return false;

            var normalized = input
                .Replace('×', '*')
                .Replace('÷', '/')
                .Replace('−', '-')
                .Replace('–', '-');

            // Only show inline calculation when input contains at least one operator or parenthesis.
            var hasOperatorOrParen = false;
            foreach (var ch in normalized)
            {
                if (ch is '+' or '-' or '*' or '/' or '%' or '(' or ')')
                {
                    hasOperatorOrParen = true;
                    break;
                }
                if (!char.IsDigit(ch) && ch != '.' && !char.IsWhiteSpace(ch))
                {
                    return false;
                }
            }

            if (!hasOperatorOrParen) return false;

            var parser = new Parser(normalized);
            if (!parser.TryParse(out var value)) return false;
            if (double.IsNaN(value) || double.IsInfinity(value)) return false;

            var rounded = Math.Round(value, 10);
            if (rounded == 0) rounded = 0; // Normalize -0 to 0.
            formatted = rounded.ToString("0.##########", CultureInfo.InvariantCulture);
            return true;
        }

        private ref struct Parser(string text)
        {
            private readonly string _text = text;
            private int _pos;

            public bool TryParse(out double result)
            {
                result = 0;
                if (!ParseExpression(out result)) return false;
                SkipWhitespace();
                return _pos == _text.Length;
            }

            private bool ParseExpression(out double result)
            {
                if (!ParseTerm(out result)) return false;

                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _text.Length) break;

                    var op = _text[_pos];
                    if (op is not ('+' or '-')) break;
                    _pos++;

                    if (!ParseTerm(out var right)) return false;
                    result = op == '+' ? result + right : result - right;
                }

                return true;
            }

            private bool ParseTerm(out double result)
            {
                if (!ParseUnary(out result)) return false;

                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _text.Length) break;

                    var op = _text[_pos];
                    if (op is not ('*' or '/' or '%')) break;
                    _pos++;

                    if (!ParseUnary(out var right)) return false;
                    if (op == '*')
                    {
                        result *= right;
                    }
                    else if (op == '/')
                    {
                        if (Math.Abs(right) < double.Epsilon) return false;
                        result /= right;
                    }
                    else
                    {
                        if (Math.Abs(right) < double.Epsilon) return false;
                        result %= right;
                    }
                }

                return true;
            }

            private bool ParseUnary(out double result)
            {
                SkipWhitespace();
                if (_pos < _text.Length && _text[_pos] == '+')
                {
                    _pos++;
                    return ParseUnary(out result);
                }

                if (_pos < _text.Length && _text[_pos] == '-')
                {
                    _pos++;
                    if (!ParseUnary(out var inner))
                    {
                        result = 0;
                        return false;
                    }
                    result = -inner;
                    return true;
                }

                return ParsePrimary(out result);
            }

            private bool ParsePrimary(out double result)
            {
                result = 0;
                SkipWhitespace();
                if (_pos >= _text.Length) return false;

                if (_text[_pos] == '(')
                {
                    _pos++;
                    if (!ParseExpression(out result)) return false;
                    SkipWhitespace();
                    if (_pos >= _text.Length || _text[_pos] != ')') return false;
                    _pos++;
                    return true;
                }

                var start = _pos;
                var hasDot = false;
                var hasDigit = false;

                while (_pos < _text.Length)
                {
                    var ch = _text[_pos];
                    if (char.IsDigit(ch))
                    {
                        hasDigit = true;
                        _pos++;
                    }
                    else if (ch == '.' && !hasDot)
                    {
                        hasDot = true;
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }

                if (!hasDigit) return false;
                var slice = _text.AsSpan(start, _pos - start);
                return double.TryParse(slice, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result);
            }

            private void SkipWhitespace()
            {
                while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos]))
                {
                    _pos++;
                }
            }
        }
    }
}
