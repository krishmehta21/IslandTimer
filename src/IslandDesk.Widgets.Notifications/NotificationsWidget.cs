using IslandDesk.Core.Events;
using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Notifications;

public sealed record NotificationEntry(
    Guid Id,
    string Title,
    string Subtitle,
    string IconGlyph,
    DateTimeOffset Timestamp,
    int Count,
    bool IsRead);

public sealed class NotificationsWidget : IWidget, IDisposable
{
    public const int MaxHistoryCount = 50;

    private static readonly string[] Keywords =
    [
        "notifications",
        "alerts",
        "toasts",
        "history",
        "quiet",
        "dnd",
        "mute",
        "streamer",
        "privacy"
    ];

    private readonly IEventBus _eventBus;
    private readonly object _sync = new();
    private readonly List<NotificationEntry> _entries = [];
    private IDisposable? _toastSubscription;

    private NotificationsView? _view;
    private bool _isQuietMode;
    private bool _isStreamerMode;
    private bool _isDisposed;

    public event Action<bool>? QuietModeChanged;
    public event Action<bool>? StreamerModeChanged;

    public bool IsQuietMode
    {
        get
        {
            lock (_sync)
            {
                return _isQuietMode;
            }
        }
        set
        {
            bool changed;
            lock (_sync)
            {
                changed = _isQuietMode != value;
                _isQuietMode = value;
            }

            if (changed)
            {
                QuietModeChanged?.Invoke(value);
                _view?.RequestSync();
            }
        }
    }

    public bool IsStreamerMode
    {
        get
        {
            lock (_sync)
            {
                return _isStreamerMode;
            }
        }
        set
        {
            bool changed;
            lock (_sync)
            {
                changed = _isStreamerMode != value;
                _isStreamerMode = value;
            }

            if (changed)
            {
                StreamerModeChanged?.Invoke(value);
                _view?.RequestSync();
            }
        }
    }

    public NotificationsWidget(IEventBus eventBus)
    {
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        _toastSubscription = _eventBus.Subscribe<ToastEvent>(OnToastReceived);
    }

    public string Id => "notifications";
    public string Title => "Notifications";
    public string IconGlyph => "\uEA8F";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view = new NotificationsView(this);
        _view.RequestSync();
        return _view;
    }

    public void OnActivate()
    {
        EnsureSubscribed();
        _view?.RequestSync();
    }

    public void OnDeactivate()
    {
        // Keep lightweight subscription active so background toasts are not missed in history.
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _toastSubscription?.Dispose();
        _toastSubscription = null;
    }

    public IReadOnlyList<NotificationEntry> GetEntriesSnapshot()
    {
        lock (_sync)
        {
            return _entries.ToArray();
        }
    }

    public int GetUnreadCount()
    {
        lock (_sync)
        {
            var unread = 0;
            foreach (var entry in _entries)
            {
                if (!entry.IsRead)
                {
                    unread++;
                }
            }

            return unread;
        }
    }

    public void MarkAsRead(Guid id)
    {
        var changed = false;
        lock (_sync)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Id == id && !_entries[i].IsRead)
                {
                    _entries[i] = _entries[i] with { IsRead = true };
                    changed = true;
                    break;
                }
            }
        }

        if (changed)
        {
            _view?.RequestSync();
        }
    }

    public void MarkAllAsRead()
    {
        var changed = false;
        lock (_sync)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                if (!_entries[i].IsRead)
                {
                    _entries[i] = _entries[i] with { IsRead = true };
                    changed = true;
                }
            }
        }

        if (changed)
        {
            _view?.RequestSync();
        }
    }

    public void ClearAll()
    {
        var hadItems = false;
        lock (_sync)
        {
            if (_entries.Count > 0)
            {
                _entries.Clear();
                hadItems = true;
            }
        }

        if (hadItems)
        {
            _view?.RequestSync();
        }
    }

    private void EnsureSubscribed()
    {
        if (_isDisposed || _toastSubscription is not null)
        {
            return;
        }

        _toastSubscription = _eventBus.Subscribe<ToastEvent>(OnToastReceived);
    }

    private void OnToastReceived(ToastEvent evt)
    {
        if (_isDisposed)
        {
            return;
        }

        var title = string.IsNullOrWhiteSpace(evt.Title) ? "Notification" : evt.Title.Trim();
        var subtitle = evt.Subtitle?.Trim() ?? string.Empty;
        var glyph = string.IsNullOrWhiteSpace(evt.IconGlyph) ? "\uEA8F" : evt.IconGlyph;
        var now = DateTimeOffset.Now;

        lock (_sync)
        {
            // Group consecutive identical notifications.
            if (_entries.Count > 0 &&
                string.Equals(_entries[0].Title, title, StringComparison.Ordinal) &&
                string.Equals(_entries[0].Subtitle, subtitle, StringComparison.Ordinal) &&
                string.Equals(_entries[0].IconGlyph, glyph, StringComparison.Ordinal))
            {
                var current = _entries[0];
                _entries[0] = current with
                {
                    Timestamp = now,
                    Count = current.Count + 1,
                    IsRead = _isQuietMode && current.IsRead
                };
            }
            else
            {
                _entries.Insert(0, new NotificationEntry(
                    Id: Guid.NewGuid(),
                    Title: title,
                    Subtitle: subtitle,
                    IconGlyph: glyph,
                    Timestamp: now,
                    Count: 1,
                    IsRead: _isQuietMode));

                while (_entries.Count > MaxHistoryCount)
                {
                    _entries.RemoveAt(_entries.Count - 1);
                }
            }
        }

        _view?.RequestSync();
    }
}
