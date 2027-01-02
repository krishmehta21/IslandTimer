using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Storage;

namespace IslandDesk.App.Readings;

/// <summary>
/// Coalesced reading provider checking due tasks via IReadingScheduler instead of
/// running a per-widget polling Timer inside NotesTasksWidget.
/// </summary>
public sealed class TaskDueReadingProvider : IIslandReadingProvider
{
    private readonly SqliteTaskStore _taskStore;
    private readonly IEventBus _eventBus;
    private readonly Dictionary<Guid, DateTimeOffset> _notifiedDueTasks = new();

    public TaskDueReadingProvider(SqliteTaskStore taskStore, IEventBus eventBus)
    {
        _taskStore = taskStore;
        _eventBus = eventBus;
    }

    public string Id => "tasks-due";
    public string DisplayName => "Due Tasks";
    public TimeSpan Interval => TimeSpan.FromSeconds(15);
    public int Priority => 90;
    public ReadingValue? Current { get; private set; }

    public Task<ReadingValue?> PollAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        IReadOnlyList<TaskItem> tasks;
        try
        {
            tasks = _taskStore.GetAll();
        }
        catch
        {
            return Task.FromResult<ReadingValue?>(null);
        }

        var dueCount = 0;
        foreach (var task in tasks)
        {
            if (task.IsDone || task.DueAt is not { } dueAt || dueAt > now)
            {
                continue;
            }

            dueCount++;
            if (!_notifiedDueTasks.TryGetValue(task.Id, out var notifiedAt) || notifiedAt != dueAt)
            {
                _notifiedDueTasks[task.Id] = dueAt;
                _eventBus.Publish(new TaskDueEvent(task.Id, task.Title, dueAt));
            }
        }

        Current = new ReadingValue(Id, dueCount > 0 ? $"{dueCount} due" : string.Empty, null, "\uE7ED", IsActive: false);
        return Task.FromResult<ReadingValue?>(Current);
    }

    public void OnClick()
    {
        _eventBus.Publish(new NavigateWidgetEvent("notes-tasks"));
    }
}
