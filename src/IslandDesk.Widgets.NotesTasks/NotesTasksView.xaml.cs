using System.Diagnostics;
using IslandDesk.Storage;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Text;

namespace IslandDesk.Widgets.NotesTasks;

public sealed record NoteListItem(string Id, string Title, string ModifiedText);

public sealed record TaskListItem(
    Guid Id,
    string Title,
    bool IsDone,
    string DueText,
    Visibility DueVisibility,
    double TitleOpacity,
    TextDecorations TitleDecorations);

public sealed partial class NotesTasksView : UserControl
{
    private readonly PlainTextNotesRepository _notesRepository;
    private readonly SqliteTaskStore _taskStore;
    private readonly Action<Guid> _onTaskChanged;

    private string? _currentNoteId;
    private bool _suppressEditorTextChanged;
    private bool _suppressSelectionChanged;
    private bool _isDirty;
    private CancellationTokenSource? _saveDebounceCts;
    private string _selectedReminderPreset = "None";

    public NotesTasksView(
        PlainTextNotesRepository notesRepository,
        SqliteTaskStore taskStore,
        Action<Guid> onTaskChanged)
    {
        _notesRepository = notesRepository;
        _taskStore = taskStore;
        _onTaskChanged = onTaskChanged;

        InitializeComponent();

        SetActiveTab(isNotes: true);
        UpdateReminderPresetButtons();
        RefreshAll();
    }

    public void RefreshAll()
    {
        RefreshNotesList(selectFirstIfNone: true);
        RefreshTasksList();
    }

    public async Task FlushPendingSaveAsync()
    {
        _saveDebounceCts?.Cancel();
        _saveDebounceCts?.Dispose();
        _saveDebounceCts = null;

        if (!_isDirty || string.IsNullOrEmpty(_currentNoteId))
        {
            return;
        }

        _isDirty = false;
        await _notesRepository.SaveNoteAsync(_currentNoteId, NoteEditorBox.Text).ConfigureAwait(false);
    }

    private void SetActiveTab(bool isNotes)
    {
        NotesPanel.Visibility = isNotes ? Visibility.Visible : Visibility.Collapsed;
        TasksPanel.Visibility = isNotes ? Visibility.Collapsed : Visibility.Visible;

        var accentBrush = ResolveBrush("IslandAccentBrush", new SolidColorBrush(Colors.Coral));
        var onAccentBrush = ResolveBrush("IslandOnAccentBrush", new SolidColorBrush(Colors.White));
        var secondaryBrush = ResolveBrush("IslandTextSecondaryBrush", new SolidColorBrush(Colors.LightGray));
        var transparentBrush = new SolidColorBrush(Colors.Transparent);

        NotesTabButton.Background = isNotes ? accentBrush : transparentBrush;
        NotesTabButton.Foreground = isNotes ? onAccentBrush : secondaryBrush;

        TasksTabButton.Background = isNotes ? transparentBrush : accentBrush;
        TasksTabButton.Foreground = isNotes ? secondaryBrush : onAccentBrush;

        if (!isNotes)
        {
            NoteStatusText.Text = string.Empty;
        }
    }

    private Brush ResolveBrush(string key, Brush fallback)
    {
        if (Resources.TryGetValue(key, out var localObj) && localObj is Brush localBrush)
        {
            return localBrush;
        }

        if (Application.Current?.Resources.TryGetValue(key, out var appObj) == true && appObj is Brush appBrush)
        {
            return appBrush;
        }

        return fallback;
    }

    private void NotesTabButton_Click(object sender, RoutedEventArgs e) => SetActiveTab(isNotes: true);

    private void TasksTabButton_Click(object sender, RoutedEventArgs e) => SetActiveTab(isNotes: false);

    private void RefreshNotesList(bool selectFirstIfNone = false)
    {
        var notes = _notesRepository.ListNotes(NoteSearchBox.Text);
        var items = notes
            .Select(n => new NoteListItem(n.Id, n.Title, n.LastModified.LocalDateTime.ToString("g")))
            .ToList();

        _suppressSelectionChanged = true;
        try
        {
            NotesListView.ItemsSource = items;

            if (_currentNoteId is not null)
            {
                var match = items.FirstOrDefault(i => i.Id == _currentNoteId);
                if (match is not null)
                {
                    NotesListView.SelectedItem = match;
                }
                else if (selectFirstIfNone && items.Count > 0)
                {
                    NotesListView.SelectedIndex = 0;
                    LoadSelectedNote(items[0].Id);
                }
            }
            else if (selectFirstIfNone && items.Count > 0)
            {
                NotesListView.SelectedIndex = 0;
                LoadSelectedNote(items[0].Id);
            }
        }
        finally
        {
            _suppressSelectionChanged = false;
        }

        UpdateEditorEnabledState();
    }

    private void LoadSelectedNote(string noteId)
    {
        _currentNoteId = noteId;
        _isDirty = false;
        _suppressEditorTextChanged = true;
        try
        {
            NoteEditorBox.Text = _notesRepository.LoadNote(noteId);
            NoteStatusText.Text = string.Empty;
        }
        finally
        {
            _suppressEditorTextChanged = false;
        }

        UpdateEditorEnabledState();
    }

    private void UpdateEditorEnabledState()
    {
        var hasNote = !string.IsNullOrEmpty(_currentNoteId);
        NoteEditorBox.IsEnabled = hasNote;
        DeleteNoteButton.IsEnabled = hasNote;
    }

    private void NoteSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshNotesList(selectFirstIfNone: false);
    }

    private async void NotesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChanged) return;

        await FlushPendingSaveAsync();

        if (NotesListView.SelectedItem is NoteListItem item)
        {
            LoadSelectedNote(item.Id);
        }
    }

    private async void NewNoteButton_Click(object sender, RoutedEventArgs e)
    {
        await FlushPendingSaveAsync();

        var newId = _notesRepository.CreateNewNoteId();
        await _notesRepository.SaveNoteAsync(newId, string.Empty);

        _currentNoteId = newId;
        RefreshNotesList(selectFirstIfNone: false);
        LoadSelectedNote(newId);
        NoteEditorBox.Focus(FocusState.Programmatic);
    }

    private void DeleteNoteButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentNoteId)) return;

        _saveDebounceCts?.Cancel();
        _isDirty = false;

        _notesRepository.DeleteNote(_currentNoteId);
        _currentNoteId = null;

        _suppressEditorTextChanged = true;
        try
        {
            NoteEditorBox.Text = string.Empty;
            NoteStatusText.Text = string.Empty;
        }
        finally
        {
            _suppressEditorTextChanged = false;
        }

        RefreshNotesList(selectFirstIfNone: true);
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_notesRepository.NotesDirectory);
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{_notesRepository.NotesDirectory}\"",
            UseShellExecute = true
        });
    }

    private async void NoteEditorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEditorTextChanged || string.IsNullOrEmpty(_currentNoteId)) return;

        _isDirty = true;
        NoteStatusText.Text = "Saving...";

        _saveDebounceCts?.Cancel();
        _saveDebounceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _saveDebounceCts = cts;

        var noteId = _currentNoteId;
        var content = NoteEditorBox.Text;

        try
        {
            await Task.Delay(400, cts.Token);
            if (cts.Token.IsCancellationRequested) return;

            await _notesRepository.SaveNoteAsync(noteId, content, cts.Token);
            _isDirty = false;
            NoteStatusText.Text = "Saved";
            RefreshNotesList(selectFirstIfNone: false);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            NoteStatusText.Text = "Save failed";
        }
    }

    private void RefreshTasksList()
    {
        var tasks = _taskStore.GetAll();
        var items = tasks.Select(t =>
        {
            var dueText = t.DueAt is { } due
                ? $"Due {due.LocalDateTime:g}"
                : string.Empty;
            return new TaskListItem(
                t.Id,
                t.Title,
                t.IsDone,
                dueText,
                t.DueAt.HasValue ? Visibility.Visible : Visibility.Collapsed,
                t.IsDone ? 0.5 : 1.0,
                t.IsDone ? TextDecorations.Strikethrough : TextDecorations.None);
        }).ToList();

        TasksListView.ItemsSource = items;
    }

    private DateTimeOffset? ResolveSelectedDueAt()
    {
        var now = DateTimeOffset.Now;
        return _selectedReminderPreset switch
        {
            "+1h" => now.AddHours(1),
            "Tonight" => GetTonight(now),
            "Tomorrow" => new DateTimeOffset(now.Date.AddDays(1).AddHours(9), now.Offset),
            _ => null
        };
    }

    private static DateTimeOffset GetTonight(DateTimeOffset now)
    {
        var tonight = new DateTimeOffset(now.Date.AddHours(19), now.Offset);
        return tonight > now ? tonight : tonight.AddDays(1);
    }

    private void AddTaskFromInput()
    {
        var title = TaskInputBox.Text.Trim();
        if (string.IsNullOrEmpty(title)) return;

        var added = _taskStore.Add(title, ResolveSelectedDueAt());
        TaskInputBox.Text = string.Empty;
        RefreshTasksList();
        _onTaskChanged(added.Id);
    }

    private void TaskInputBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            AddTaskFromInput();
        }
    }

    private void AddTaskButton_Click(object sender, RoutedEventArgs e)
    {
        AddTaskFromInput();
    }

    private async void PasteTasksButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dataPackageView = Clipboard.GetContent();
            if (!dataPackageView.Contains(StandardDataFormats.Text)) return;

            var rawText = await dataPackageView.GetTextAsync();
            if (string.IsNullOrWhiteSpace(rawText)) return;

            var dueAt = ResolveSelectedDueAt();
            var lines = rawText.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var line in lines)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    var added = _taskStore.Add(line, dueAt);
                    _onTaskChanged(added.Id);
                }
            }

            RefreshTasksList();
        }
        catch
        {
        }
    }

    private void ReminderPresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string preset })
        {
            _selectedReminderPreset = preset;
            UpdateReminderPresetButtons();
        }
    }

    private void UpdateReminderPresetButtons()
    {
        var accentBrush = ResolveBrush("IslandAccentBrush", new SolidColorBrush(Colors.Coral));
        var onAccentBrush = ResolveBrush("IslandOnAccentBrush", new SolidColorBrush(Colors.White));
        var cardBrush = ResolveBrush("IslandCardBrush", new SolidColorBrush(Colors.Transparent));
        var borderBrush = ResolveBrush("IslandBorderBrush", new SolidColorBrush(Colors.Gray));
        var secondaryBrush = ResolveBrush("IslandTextSecondaryBrush", new SolidColorBrush(Colors.LightGray));

        Button[] buttons = [PresetNoneButton, Preset1hButton, PresetTonightButton, PresetTomorrowButton];
        foreach (var btn in buttons)
        {
            var isSelected = string.Equals(btn.Tag as string, _selectedReminderPreset, StringComparison.Ordinal);
            btn.Background = isSelected ? accentBrush : cardBrush;
            btn.BorderBrush = isSelected ? accentBrush : borderBrush;
            btn.Foreground = isSelected ? onAccentBrush : secondaryBrush;
        }
    }

    private void ClearDoneButton_Click(object sender, RoutedEventArgs e)
    {
        _taskStore.ClearDone();
        RefreshTasksList();
    }

    private void TaskCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: Guid taskId } cb)
        {
            _taskStore.SetDone(taskId, cb.IsChecked == true);
            RefreshTasksList();
            _onTaskChanged(taskId);
        }
    }

    private void SnoozeTaskButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid taskId })
        {
            _taskStore.Snooze(taskId, TimeSpan.FromMinutes(10));
            RefreshTasksList();
            _onTaskChanged(taskId);
        }
    }

    private void DeleteTaskButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid taskId })
        {
            _taskStore.Delete(taskId);
            RefreshTasksList();
            _onTaskChanged(taskId);
        }
    }
}
