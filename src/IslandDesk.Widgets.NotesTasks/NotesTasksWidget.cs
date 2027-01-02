using IslandDesk.Core.Events;
using IslandDesk.Core.Widgets;
using IslandDesk.Storage;

namespace IslandDesk.Widgets.NotesTasks;

public sealed class NotesTasksWidget : IWidget, IDisposable
{
    private readonly PlainTextNotesRepository _notesRepository;
    private readonly SqliteTaskStore _taskStore;
    private readonly IEventBus _eventBus;
    private readonly object _sync = new();
    private readonly Dictionary<Guid, DateTimeOffset> _notifiedDueTasks = new();

    private NotesTasksView? _view;
    private bool _disposed;

    public string Id => "notes-tasks";
    public string Title => "Notes & tasks";
    public string IconGlyph => "\uE70B";
    public string[] SearchKeywords => ["notes", "tasks", "todo", "reminders", "text"];
    public IWidgetSettingsSchema? SettingsSchema => null;

    public NotesTasksWidget(
        PlainTextNotesRepository notesRepository,
        SqliteTaskStore taskStore,
        IEventBus eventBus)
    {
        _notesRepository = notesRepository ?? throw new ArgumentNullException(nameof(notesRepository));
        _taskStore = taskStore ?? throw new ArgumentNullException(nameof(taskStore));
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
    }

    public object CreateView()
    {
        _view = new NotesTasksView(_notesRepository, _taskStore, OnTaskChanged);
        return _view;
    }

    public void OnActivate()
    {
        if (_disposed) return;
        _view?.RefreshAll();
    }

    public void OnDeactivate()
    {
        _ = _view?.FlushPendingSaveAsync();
    }

    internal void CheckDueTasks()
    {
        if (_disposed) return;

        var now = DateTimeOffset.UtcNow;
        IReadOnlyList<TaskItem> tasks;
        try
        {
            tasks = _taskStore.GetAll();
        }
        catch
        {
            return;
        }

        foreach (var task in tasks)
        {
            if (task.IsDone || task.DueAt is not { } dueAt || dueAt > now)
            {
                continue;
            }

            bool shouldPublish;
            lock (_sync)
            {
                if (_notifiedDueTasks.TryGetValue(task.Id, out var notifiedDueAt) && notifiedDueAt == dueAt)
                {
                    shouldPublish = false;
                }
                else
                {
                    _notifiedDueTasks[task.Id] = dueAt;
                    shouldPublish = true;
                }
            }

            if (shouldPublish)
            {
                _eventBus.Publish(new TaskDueEvent(task.Id, task.Title, dueAt));
            }
        }
    }

    private void OnTaskChanged(Guid taskId)
    {
        lock (_sync)
        {
            _notifiedDueTasks.Remove(taskId);
        }

        CheckDueTasks();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        OnDeactivate();
    }
}
