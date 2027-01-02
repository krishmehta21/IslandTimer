using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using DataClipboard = Windows.ApplicationModel.DataTransfer.Clipboard;

namespace IslandDesk.Widgets.Clipboard;

public sealed record ClipboardHistoryItem(
    Guid Id,
    string Text,
    string PreviewText,
    string FullTextTooltip,
    string MetaText,
    bool IsPinned,
    Visibility PinnedVisibility,
    Visibility UnpinnedVisibility,
    string PinTooltip,
    string PinAutomationName);

public sealed partial class ClipboardView : UserControl, IDisposable
{
    private const int MaxItems = 200;

    private sealed class ClipboardEntry
    {
        public required Guid Id { get; init; }
        public required string Text { get; init; }
        public required DateTimeOffset CapturedAt { get; set; }
        public bool IsPinned { get; set; }
    }

    private readonly List<ClipboardEntry> _entries = [];
    private readonly DispatcherQueue? _dispatcherQueue;
    private bool _isPaused;
    private bool _subscribed;
    private bool _disposed;
    private string? _lastSelfCopiedText;
    private DateTimeOffset _suppressSelfCopyUntil = DateTimeOffset.MinValue;

    public ClipboardView()
    {
        InitializeComponent();
        _dispatcherQueue = DispatcherQueue;
        EnsureSubscribed();
        CaptureCurrentClipboardSafely();
        RefreshUI();
    }

    public void OnWidgetActivated()
    {
        if (_disposed)
        {
            return;
        }

        EnsureSubscribed();
        if (!_isPaused)
        {
            CaptureCurrentClipboardSafely();
        }

        RefreshUI();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_subscribed)
        {
            try
            {
                DataClipboard.ContentChanged -= OnClipboardContentChanged;
            }
            catch
            {
            }

            _subscribed = false;
        }
    }

    private void EnsureSubscribed()
    {
        if (_subscribed || _disposed)
        {
            return;
        }

        try
        {
            DataClipboard.ContentChanged += OnClipboardContentChanged;
            _subscribed = true;
        }
        catch
        {
        }
    }

    private void OnClipboardContentChanged(object? sender, object e)
    {
        if (_disposed || _isPaused)
        {
            return;
        }

        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (!_disposed && !_isPaused)
            {
                CaptureCurrentClipboardSafely();
            }
        });
    }

    private async void CaptureCurrentClipboardSafely()
    {
        if (_disposed || _isPaused)
        {
            return;
        }

        try
        {
            var dataPackageView = DataClipboard.GetContent();
            if (!dataPackageView.Contains(StandardDataFormats.Text))
            {
                return;
            }

            var text = await dataPackageView.GetTextAsync();
            if (_disposed || _isPaused || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (DateTimeOffset.UtcNow <= _suppressSelfCopyUntil &&
                string.Equals(text, _lastSelfCopiedText, StringComparison.Ordinal))
            {
                return;
            }

            RecordText(text);
        }
        catch
        {
        }
    }

    private void RecordText(string text)
    {
        var now = DateTimeOffset.Now;
        var existing = _entries.FirstOrDefault(item => string.Equals(item.Text, text, StringComparison.Ordinal));
        if (existing is not null)
        {
            existing.CapturedAt = now;
        }
        else
        {
            _entries.Add(new ClipboardEntry
            {
                Id = Guid.NewGuid(),
                Text = text,
                CapturedAt = now,
                IsPinned = false
            });

            EnforceCap();
        }

        RefreshUI();
    }

    private void EnforceCap()
    {
        while (_entries.Count > MaxItems)
        {
            var oldestUnpinned = _entries
                .Where(entry => !entry.IsPinned)
                .OrderBy(entry => entry.CapturedAt)
                .FirstOrDefault();

            if (oldestUnpinned is not null)
            {
                _entries.Remove(oldestUnpinned);
            }
            else
            {
                // All 200 items are pinned; drop oldest pinned to strictly honor the 200-item cap.
                var oldest = _entries.OrderBy(entry => entry.CapturedAt).FirstOrDefault();
                if (oldest is null)
                {
                    break;
                }

                _entries.Remove(oldest);
            }
        }
    }

    private void OnTogglePauseClick(object sender, RoutedEventArgs e)
    {
        _isPaused = !_isPaused;
        UpdatePauseVisuals();
        ShowStatus(_isPaused ? "Capture paused" : "Capture resumed");
    }

    private void UpdatePauseVisuals()
    {
        PauseBackgroundNormal.Opacity = _isPaused ? 0 : 1;
        PauseBackgroundActive.Opacity = _isPaused ? 1 : 0;

        PauseGlyphActive.Visibility = _isPaused ? Visibility.Collapsed : Visibility.Visible;
        PauseGlyphPaused.Visibility = _isPaused ? Visibility.Visible : Visibility.Collapsed;

        PauseLabelActive.Visibility = _isPaused ? Visibility.Collapsed : Visibility.Visible;
        PauseLabelPaused.Visibility = _isPaused ? Visibility.Visible : Visibility.Collapsed;

        PausedBanner.Visibility = _isPaused ? Visibility.Visible : Visibility.Collapsed;

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            PauseCaptureButton,
            _isPaused ? "Resume clipboard capture" : "Pause clipboard capture");
        ToolTipService.SetToolTip(
            PauseCaptureButton,
            _isPaused ? "Resume capturing new clipboard text" : "Pause capturing new clipboard text");
    }

    private void OnClearUnpinnedClick(object sender, RoutedEventArgs e)
    {
        var removedCount = _entries.RemoveAll(entry => !entry.IsPinned);
        if (removedCount == 0)
        {
            return;
        }

        RefreshUI();
        ShowStatus(removedCount == 1 ? "Cleared 1 unpinned item" : $"Cleared {removedCount} unpinned items");
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ClearSearchButton.Visibility = string.IsNullOrEmpty(SearchBox.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;
        RefreshUI();
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnTogglePinClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var entry = _entries.FirstOrDefault(item => item.Id == id);
            if (entry is null)
            {
                return;
            }

            entry.IsPinned = !entry.IsPinned;
            RefreshUI();
            ShowStatus(entry.IsPinned ? "Pinned item" : "Unpinned item");
        }
    }

    private void OnCopyAgainClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var entry = _entries.FirstOrDefault(item => item.Id == id);
            if (entry is null)
            {
                return;
            }

            try
            {
                _lastSelfCopiedText = entry.Text;
                _suppressSelfCopyUntil = DateTimeOffset.UtcNow.AddMilliseconds(750);

                var package = new DataPackage
                {
                    RequestedOperation = DataPackageOperation.Copy
                };
                package.SetText(entry.Text);
                DataClipboard.SetContent(package);
                DataClipboard.Flush();

                entry.CapturedAt = DateTimeOffset.Now;
                RefreshUI();
                ShowStatus("Copied to clipboard");
            }
            catch (Exception ex)
            {
                ShowStatus($"Could not copy item: {ex.Message}");
            }
        }
    }

    private void OnDeleteItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var index = _entries.FindIndex(item => item.Id == id);
            if (index < 0)
            {
                return;
            }

            _entries.RemoveAt(index);
            RefreshUI();
            ShowStatus("Deleted item");
        }
    }

    private void RefreshUI()
    {
        var query = SearchBox.Text.Trim();
        var filtered = _entries
            .Where(entry => string.IsNullOrEmpty(query) ||
                            entry.Text.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(entry => entry.IsPinned)
            .ThenByDescending(entry => entry.CapturedAt)
            .Select(ToViewItem)
            .ToList();

        HistoryListView.ItemsSource = filtered;

        var hasMatches = filtered.Count > 0;
        HistoryListView.Visibility = hasMatches ? Visibility.Visible : Visibility.Collapsed;
        EmptyStateCard.Visibility = hasMatches ? Visibility.Collapsed : Visibility.Visible;

        if (!hasMatches)
        {
            if (_entries.Count == 0)
            {
                EmptyTitleText.Text = "No clipboard history yet";
                EmptySubtitleText.Text = "Copy text anywhere on your PC. History stays strictly local in memory.";
            }
            else
            {
                EmptyTitleText.Text = "No matching items";
                EmptySubtitleText.Text = "Try a different search query or clear the filter.";
            }
        }

        var unpinnedCount = _entries.Count(entry => !entry.IsPinned);
        ClearUnpinnedButton.IsEnabled = unpinnedCount > 0;

        var pinnedCount = _entries.Count - unpinnedCount;
        SummaryText.Text = pinnedCount > 0
            ? $"{_entries.Count} / {MaxItems} · {pinnedCount} pinned · Local only"
            : $"{_entries.Count} / {MaxItems} · Local only";
    }

    private static ClipboardHistoryItem ToViewItem(ClipboardEntry entry)
    {
        var preview = BuildPreview(entry.Text);
        var tooltip = entry.Text.Length > 400 ? $"{entry.Text[..400]}…" : entry.Text;
        var charLabel = entry.Text.Length == 1 ? "1 char" : $"{entry.Text.Length} chars";
        var meta = $"{entry.CapturedAt.LocalDateTime:t} · {charLabel}";

        return new ClipboardHistoryItem(
            entry.Id,
            entry.Text,
            preview,
            tooltip,
            meta,
            entry.IsPinned,
            entry.IsPinned ? Visibility.Visible : Visibility.Collapsed,
            entry.IsPinned ? Visibility.Collapsed : Visibility.Visible,
            entry.IsPinned ? "Unpin item" : "Pin item",
            entry.IsPinned ? "Unpin clipboard item" : "Pin clipboard item");
    }

    private static string BuildPreview(string text)
    {
        var collapsed = string.Join(" ", text.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (string.IsNullOrEmpty(collapsed))
        {
            return "(whitespace)";
        }

        return collapsed.Length > 240 ? $"{collapsed[..240]}…" : collapsed;
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusText.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
    }
}
