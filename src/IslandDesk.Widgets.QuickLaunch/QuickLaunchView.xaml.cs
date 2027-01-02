using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace IslandDesk.Widgets.QuickLaunch;

public sealed record CustomLaunchEntry(string Id, string Name, string TargetPath);

public sealed record CustomLaunchItem(
    string Id,
    string Name,
    string TargetPath,
    string IconGlyph,
    string LaunchAutomationName,
    string RemoveAutomationName);

public sealed partial class QuickLaunchView : UserControl
{
    private sealed record BuiltInTool(string Key, string Name, string FileName, string? FallbackFileName = null);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly Dictionary<string, BuiltInTool> BuiltInTools = new(StringComparer.OrdinalIgnoreCase)
    {
        ["terminal"] = new("terminal", "Terminal", "wt.exe", "cmd.exe"),
        ["notepad"] = new("notepad", "Notepad", "notepad.exe"),
        ["calculator"] = new("calculator", "Calculator", "calc.exe"),
        ["explorer"] = new("explorer", "File Explorer", "explorer.exe"),
        ["taskmgr"] = new("taskmgr", "Task Manager", "taskmgr.exe"),
        ["settings"] = new("settings", "Settings", "ms-settings:"),
        ["snipping"] = new("snipping", "Snipping Tool", "snippingtool.exe", "ms-screenclip:"),
        ["control"] = new("control", "Control Panel", "control.exe")
    };

    private readonly string _storagePath;
    private readonly List<CustomLaunchEntry> _entries = [];

    public QuickLaunchView()
    {
        _storagePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IslandDesk",
            "quick-launch.json");

        InitializeComponent();
        RefreshCustomItems();
    }

    public void RefreshCustomItems()
    {
        LoadEntries();
        BindCustomItems();
    }

    private void LoadEntries()
    {
        _entries.Clear();
        try
        {
            if (!File.Exists(_storagePath))
            {
                return;
            }

            var json = File.ReadAllText(_storagePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            var loaded = JsonSerializer.Deserialize<List<CustomLaunchEntry>>(json, JsonOptions);
            if (loaded is null)
            {
                return;
            }

            foreach (var entry in loaded)
            {
                if (entry is not null && !string.IsNullOrWhiteSpace(entry.TargetPath))
                {
                    var id = string.IsNullOrWhiteSpace(entry.Id) ? Guid.NewGuid().ToString("N") : entry.Id;
                    var name = string.IsNullOrWhiteSpace(entry.Name) ? DeriveName(entry.TargetPath) : entry.Name.Trim();
                    _entries.Add(new CustomLaunchEntry(id, name, entry.TargetPath.Trim()));
                }
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"Could not load shortcuts: {ex.Message}");
        }
    }

    private bool SaveEntries()
    {
        try
        {
            var directory = Path.GetDirectoryName(_storagePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = $"{_storagePath}.tmp";
            var json = JsonSerializer.Serialize(_entries, JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _storagePath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            ShowStatus($"Could not save shortcuts: {ex.Message}");
            return false;
        }
    }

    private void BindCustomItems()
    {
        var items = _entries
            .Select(entry => new CustomLaunchItem(
                entry.Id,
                entry.Name,
                entry.TargetPath,
                ResolveIconGlyph(entry.TargetPath),
                $"Launch {entry.Name}",
                $"Remove {entry.Name}"))
            .ToList();

        CustomItemsListView.ItemsSource = items;
        var hasItems = items.Count > 0;
        CustomItemsListView.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        EmptyCustomCard.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        CustomCountText.Text = items.Count.ToString();
        SummaryText.Text = items.Count switch
        {
            0 => "8 built-in tools",
            1 => "8 built-in · 1 custom",
            _ => $"8 built-in · {items.Count} custom"
        };
    }

    private void OnToggleAddClick(object sender, RoutedEventArgs e)
    {
        var isOpening = AddPanel.Visibility != Visibility.Visible;
        AddPanel.Visibility = isOpening ? Visibility.Visible : Visibility.Collapsed;
        if (isOpening)
        {
            CustomPathBox.Focus(FocusState.Programmatic);
        }
    }

    private void OnCancelAddClick(object sender, RoutedEventArgs e)
    {
        CloseAddPanel();
    }

    private void OnSaveCustomClick(object sender, RoutedEventArgs e)
    {
        AddCustomEntry();
    }

    private void OnAddInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            AddCustomEntry();
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CloseAddPanel();
        }
    }

    private void AddCustomEntry()
    {
        var rawPath = CustomPathBox.Text.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            ShowStatus("Enter an app, folder, or URI path.");
            CustomPathBox.Focus(FocusState.Programmatic);
            return;
        }

        if (_entries.Any(e => string.Equals(e.TargetPath, rawPath, StringComparison.OrdinalIgnoreCase)))
        {
            ShowStatus("That shortcut is already saved.");
            return;
        }

        var name = string.IsNullOrWhiteSpace(CustomLabelBox.Text)
            ? DeriveName(rawPath)
            : CustomLabelBox.Text.Trim();

        _entries.Add(new CustomLaunchEntry(Guid.NewGuid().ToString("N"), name, rawPath));
        if (SaveEntries())
        {
            BindCustomItems();
            CloseAddPanel();
            ShowStatus($"Added {name}");
        }
        else
        {
            _entries.RemoveAt(_entries.Count - 1);
        }
    }

    private void CloseAddPanel()
    {
        CustomLabelBox.Text = string.Empty;
        CustomPathBox.Text = string.Empty;
        AddPanel.Visibility = Visibility.Collapsed;
    }

    private void OnBuiltInLaunchClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string key } && BuiltInTools.TryGetValue(key, out var tool))
        {
            if (TryStartTarget(tool.FileName) ||
                (!string.IsNullOrEmpty(tool.FallbackFileName) && TryStartTarget(tool.FallbackFileName)))
            {
                ShowStatus($"Opened {tool.Name}");
            }
            else
            {
                ShowStatus($"Could not open {tool.Name}");
            }
        }
    }

    private void OnCustomLaunchClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string id })
        {
            var entry = _entries.FirstOrDefault(item => item.Id == id);
            if (entry is null)
            {
                return;
            }

            if (TryStartTarget(entry.TargetPath))
            {
                ShowStatus($"Opened {entry.Name}");
            }
            else
            {
                ShowStatus($"Could not open {entry.Name}");
            }
        }
    }

    private void OnRemoveCustomClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string id })
        {
            var index = _entries.FindIndex(item => item.Id == id);
            if (index < 0)
            {
                return;
            }

            var removed = _entries[index];
            _entries.RemoveAt(index);
            if (SaveEntries())
            {
                BindCustomItems();
                ShowStatus($"Removed {removed.Name}");
            }
            else
            {
                _entries.Insert(index, removed);
            }
        }
    }

    private static bool TryStartTarget(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string DeriveName(string targetPath)
    {
        var trimmed = targetPath.Trim().TrimEnd('\\', '/');
        if (trimmed.Contains("://", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var fileName = Path.GetFileNameWithoutExtension(trimmed);
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            return fileName;
        }

        var segment = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(segment) ? targetPath.Trim() : segment;
    }

    private static string ResolveIconGlyph(string targetPath)
    {
        try
        {
            if (Directory.Exists(targetPath))
            {
                return "\uE8B7"; // Folder
            }

            if (targetPath.Contains("://", StringComparison.Ordinal) ||
                targetPath.StartsWith("ms-", StringComparison.OrdinalIgnoreCase))
            {
                return "\uE71B"; // Link
            }

            if (targetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                targetPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                return "\uE7AC"; // App
            }
        }
        catch
        {
        }

        return "\uE7C3"; // File
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusText.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
    }
}
