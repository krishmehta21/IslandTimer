using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace IslandDesk.Widgets.Shelf;

public sealed record ShelfItem(
    Guid Id,
    string Name,
    string FullPath,
    string DirectoryPath,
    string DetailText,
    string IconGlyph,
    string CopyAutomationName,
    string OpenFolderAutomationName,
    string RemoveAutomationName);

public sealed partial class ShelfView : UserControl
{
    private readonly List<ShelfItem> _items = [];

    public ShelfView()
    {
        InitializeComponent();
        RefreshUI();
    }

    public void RefreshSummary()
    {
        RefreshUI();
    }

    private void OnZoneDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            if (e.DragUIOverride is { } uiOverride)
            {
                uiOverride.Caption = "Stage on Shelf";
                uiOverride.IsCaptionVisible = true;
                uiOverride.IsGlyphVisible = false;
            }

            SetDropHighlight(active: true);
        }
        else
        {
            e.AcceptedOperation = DataPackageOperation.None;
            SetDropHighlight(active: false);
        }

        e.Handled = true;
    }

    private void OnZoneDragEnter(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            SetDropHighlight(active: true);
        }
    }

    private void OnZoneDragLeave(object sender, DragEventArgs e)
    {
        SetDropHighlight(active: false);
    }

    private async void OnZoneDrop(object sender, DragEventArgs e)
    {
        SetDropHighlight(active: false);
        e.Handled = true;

        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        var deferral = e.GetDeferral();
        try
        {
            var storageItems = await e.DataView.GetStorageItemsAsync();
            var addedCount = 0;

            foreach (var storageItem in storageItems)
            {
                var path = storageItem.Path;
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                if (_items.Any(existing => string.Equals(existing.FullPath, path, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                _items.Insert(0, CreateShelfItem(storageItem));
                addedCount++;
            }

            if (addedCount > 0)
            {
                RefreshUI();
                ShowStatus(addedCount == 1 ? "Staged 1 item · Original untouched" : $"Staged {addedCount} items · Originals untouched");
            }
            else if (storageItems.Count > 0)
            {
                ShowStatus("Dropped items are already staged.");
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"Could not stage dropped items: {ex.Message}");
        }
        finally
        {
            deferral.Complete();
        }
    }

    private static ShelfItem CreateShelfItem(IStorageItem storageItem)
    {
        var fullPath = storageItem.Path;
        var isFolder = storageItem is StorageFolder;
        var name = string.IsNullOrWhiteSpace(storageItem.Name)
            ? Path.GetFileName(fullPath.TrimEnd('\\', '/'))
            : storageItem.Name;
        if (string.IsNullOrWhiteSpace(name))
        {
            name = fullPath;
        }

        var dir = isFolder ? fullPath : (Path.GetDirectoryName(fullPath) ?? fullPath);
        var detail = BuildDetailText(fullPath, isFolder);

        return new ShelfItem(
            Guid.NewGuid(),
            name,
            fullPath,
            dir,
            detail,
            isFolder ? "\uE8B7" : "\uE7C3",
            $"Copy path for {name}",
            $"Open folder for {name}",
            $"Remove {name} from shelf");
    }

    private static string BuildDetailText(string fullPath, bool isFolder)
    {
        if (isFolder)
        {
            return $"Folder · {fullPath}";
        }

        var ext = Path.GetExtension(fullPath).TrimStart('.').ToUpperInvariant();
        try
        {
            var info = new FileInfo(fullPath);
            if (info.Exists)
            {
                var size = FormatBytes(info.Length);
                return string.IsNullOrEmpty(ext) ? $"{size} · {fullPath}" : $"{size} · {ext} · {fullPath}";
            }
        }
        catch
        {
        }

        return string.IsNullOrEmpty(ext) ? fullPath : $"{ext} · {fullPath}";
    }

    private static string FormatBytes(long bytes)
    {
        const double Kb = 1024.0;
        const double Mb = Kb * 1024.0;
        const double Gb = Mb * 1024.0;

        return bytes switch
        {
            < 1024 => $"{bytes} B",
            < 1024 * 1024 => $"{bytes / Kb:0.#} KB",
            < 1024L * 1024 * 1024 => $"{bytes / Mb:0.#} MB",
            _ => $"{bytes / Gb:0.##} GB"
        };
    }

    private void OnCopyPathClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var item = _items.FirstOrDefault(x => x.Id == id);
            if (item is null)
            {
                return;
            }

            try
            {
                var package = new DataPackage
                {
                    RequestedOperation = DataPackageOperation.Copy
                };
                package.SetText(item.FullPath);
                Clipboard.SetContent(package);
                Clipboard.Flush();
                ShowStatus($"Copied path for {item.Name}");
            }
            catch (Exception ex)
            {
                ShowStatus($"Could not copy path: {ex.Message}");
            }
        }
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var item = _items.FirstOrDefault(x => x.Id == id);
            if (item is null)
            {
                return;
            }

            try
            {
                if (File.Exists(item.FullPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"/select,\"{item.FullPath}\"",
                        UseShellExecute = true
                    });
                    ShowStatus($"Revealed {item.Name}");
                }
                else if (Directory.Exists(item.FullPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"\"{item.FullPath}\"",
                        UseShellExecute = true
                    });
                    ShowStatus($"Opened {item.Name}");
                }
                else if (Directory.Exists(item.DirectoryPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"\"{item.DirectoryPath}\"",
                        UseShellExecute = true
                    });
                    ShowStatus($"Opened parent folder for {item.Name}");
                }
                else
                {
                    ShowStatus("Original path is no longer available.");
                }
            }
            catch (Exception ex)
            {
                ShowStatus($"Could not open folder: {ex.Message}");
            }
        }
    }

    private void OnRemoveItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var index = _items.FindIndex(x => x.Id == id);
            if (index < 0)
            {
                return;
            }

            var removed = _items[index];
            _items.RemoveAt(index);
            RefreshUI();
            ShowStatus($"Removed {removed.Name} · Original untouched");
        }
    }

    private void OnClearAllClick(object sender, RoutedEventArgs e)
    {
        var count = _items.Count;
        if (count == 0)
        {
            return;
        }

        _items.Clear();
        RefreshUI();
        ShowStatus(count == 1 ? "Cleared 1 staged item · Original untouched" : $"Cleared {count} staged items · Originals untouched");
    }

    private void RefreshUI()
    {
        var hasItems = _items.Count > 0;
        ShelfListView.ItemsSource = null;
        ShelfListView.ItemsSource = _items.ToList();

        EmptyDropZone.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        PopulatedPanel.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        ClearAllButton.IsEnabled = hasItems;
        SummaryText.Text = _items.Count switch
        {
            0 => "0 staged · Originals untouched",
            1 => "1 staged · Original untouched",
            _ => $"{_items.Count} staged · Originals untouched"
        };
    }

    private void SetDropHighlight(bool active)
    {
        var opacity = active ? 1.0 : 0.0;
        EmptyDropHighlightBorder.Opacity = opacity;
        CompactDropHighlightBorder.Opacity = opacity;
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusText.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
    }
}
