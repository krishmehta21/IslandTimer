using IslandDesk.Core.Services;
using IslandDesk.Storage;
using Xunit;

namespace IslandDesk.Tests;

public sealed class StorageTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"IslandDeskTests_{Guid.NewGuid():N}");

    [Fact]
    public async Task SettingsService_SavesLoadsAndExports()
    {
        var bus = new EventBus();
        var svc = new JsonSettingsService(bus, _tempDir);
        await svc.LoadAsync();
        await svc.UpdateAsync(s => s.Theme.AccentHex = "#123456");

        var svc2 = new JsonSettingsService(bus, _tempDir);
        await svc2.LoadAsync();
        Assert.Equal("#123456", svc2.Current.Theme.AccentHex);

        var exportPath = Path.Combine(_tempDir, "export.json");
        await svc2.ExportAsync(exportPath);
        Assert.True(File.Exists(exportPath));
    }

    [Fact]
    public async Task NotesAndTasks_PersistCorrectly()
    {
        var notes = new PlainTextNotesRepository(_tempDir);
        var id = notes.CreateNewNoteId();
        await notes.SaveNoteAsync(id, "Hello IslandDesk\nSecond line");
        Assert.Single(notes.ListNotes("IslandDesk"));

        var tasks = new SqliteTaskStore(_tempDir);
        var t = tasks.Add("Test task", DateTimeOffset.UtcNow.AddMinutes(30));
        Assert.Single(tasks.GetAll());
        tasks.SetDone(t.Id, true);
        Assert.True(tasks.GetAll()[0].IsDone);
        tasks.ClearDone();
        Assert.Empty(tasks.GetAll());
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
