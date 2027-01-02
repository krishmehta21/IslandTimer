using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace IslandDesk.Widgets.Notifications;

public sealed class NotificationItemViewModel
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string DisplaySubtitle { get; init; }
    public required string IconGlyph { get; init; }
    public required string TimeText { get; init; }
    public required string CountText { get; init; }
    public required Visibility UnreadVisibility { get; init; }
    public required Visibility CountBadgeVisibility { get; init; }
    public required Visibility SubtitleVisibility { get; init; }
    public required double ItemOpacity { get; init; }
}

public sealed partial class NotificationsView : UserControl
{
    private readonly NotificationsWidget _widget;
    private readonly DispatcherQueue? _dispatcherQueue;

    public NotificationsView(NotificationsWidget widget)
    {
        _widget = widget ?? throw new ArgumentNullException(nameof(widget));
        InitializeComponent();
        _dispatcherQueue = global::Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread() ?? DispatcherQueue;
        Loaded += (_, _) => SyncUi();
    }

    public void RequestSync()
    {
        var queue = _dispatcherQueue ?? DispatcherQueue;
        if (queue is null)
        {
            return;
        }

        if (queue.HasThreadAccess)
        {
            SyncUi();
            return;
        }

        queue.TryEnqueue(SyncUi);
    }

    private void SyncUi()
    {
        var quiet = _widget.IsQuietMode;
        var streamer = _widget.IsStreamerMode;

        QuietModeToggle.IsChecked = quiet;
        QuietInactiveBorder.Visibility = quiet ? Visibility.Collapsed : Visibility.Visible;
        QuietActiveBorder.Visibility = quiet ? Visibility.Visible : Visibility.Collapsed;

        StreamerModeToggle.IsChecked = streamer;
        StreamerInactiveBorder.Visibility = streamer ? Visibility.Collapsed : Visibility.Visible;
        StreamerActiveBorder.Visibility = streamer ? Visibility.Visible : Visibility.Collapsed;

        var entries = _widget.GetEntriesSnapshot();
        var unreadCount = _widget.GetUnreadCount();

        UnreadBadgeText.Text = quiet ? "Quiet" : unreadCount.ToString();
        MarkAllReadButton.IsEnabled = unreadCount > 0;
        ClearAllButton.IsEnabled = entries.Count > 0;

        if (entries.Count == 0)
        {
            EmptyStatePanel.Visibility = Visibility.Visible;
            HistoryScrollViewer.Visibility = Visibility.Collapsed;
            HistoryList.ItemsSource = null;
            return;
        }

        var items = new List<NotificationItemViewModel>(entries.Count);
        foreach (var entry in entries)
        {
            var hasSubtitle = !string.IsNullOrEmpty(entry.Subtitle);
            var displaySubtitle = streamer
                ? "Body hidden in Streamer Mode"
                : entry.Subtitle;

            items.Add(new NotificationItemViewModel
            {
                Id = entry.Id,
                Title = entry.Title,
                DisplaySubtitle = displaySubtitle,
                IconGlyph = entry.IconGlyph,
                TimeText = entry.Timestamp.ToString("HH:mm:ss"),
                CountText = $"×{entry.Count}",
                UnreadVisibility = entry.IsRead ? Visibility.Collapsed : Visibility.Visible,
                CountBadgeVisibility = entry.Count > 1 ? Visibility.Visible : Visibility.Collapsed,
                SubtitleVisibility = (hasSubtitle || streamer) ? Visibility.Visible : Visibility.Collapsed,
                ItemOpacity = entry.IsRead ? 0.72 : 1.0
            });
        }

        HistoryList.ItemsSource = items;
        EmptyStatePanel.Visibility = Visibility.Collapsed;
        HistoryScrollViewer.Visibility = Visibility.Visible;
    }

    private void OnQuietModeClick(object sender, RoutedEventArgs e)
    {
        _widget.IsQuietMode = QuietModeToggle.IsChecked == true;
    }

    private void OnStreamerModeClick(object sender, RoutedEventArgs e)
    {
        _widget.IsStreamerMode = StreamerModeToggle.IsChecked == true;
    }

    private void OnMarkAllReadClick(object sender, RoutedEventArgs e)
    {
        _widget.MarkAllAsRead();
    }

    private void OnClearAllClick(object sender, RoutedEventArgs e)
    {
        _widget.ClearAll();
    }

    private void OnMarkItemReadClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid id })
        {
            _widget.MarkAsRead(id);
        }
    }
}
