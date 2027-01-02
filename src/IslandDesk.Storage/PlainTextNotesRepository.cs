namespace IslandDesk.Storage;

public sealed record NoteEntry(string Id, string Title, string FilePath, DateTimeOffset LastModified, string Preview);

public sealed class PlainTextNotesRepository
{
    public string NotesDirectory { get; }

    public PlainTextNotesRepository(string? baseDirectory = null)
    {
        var root = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IslandDesk");
        NotesDirectory = Path.Combine(root, "Notes");
        Directory.CreateDirectory(NotesDirectory);
    }

    public IReadOnlyList<NoteEntry> ListNotes(string? searchQuery = null)
    {
        var files = Directory.EnumerateFiles(NotesDirectory, "*.txt", SearchOption.TopDirectoryOnly)
            .Select(path =>
            {
                var info = new FileInfo(path);
                var id = Path.GetFileNameWithoutExtension(path);
                var content = SafeReadText(path);
                var firstLine = content.Split('\n', 2)[0].Trim();
                var title = string.IsNullOrWhiteSpace(firstLine) ? id : firstLine;
                var preview = content.Length > 120 ? content[..120] : content;
                return new NoteEntry(id, title, path, info.LastWriteTimeUtc, preview);
            })
            .OrderByDescending(n => n.LastModified)
            .ToList();

        if (string.IsNullOrWhiteSpace(searchQuery))
        {
            return files;
        }

        var q = searchQuery.Trim();
        return files
            .Where(n => n.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        SafeReadText(n.FilePath).Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public string LoadNote(string id)
    {
        var path = GetNotePath(id);
        return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
    }

    public async Task SaveNoteAsync(string id, string content, CancellationToken ct = default)
    {
        Directory.CreateDirectory(NotesDirectory);
        var path = GetNotePath(id);
        await File.WriteAllTextAsync(path, content, ct).ConfigureAwait(false);
    }

    public string CreateNewNoteId() => $"note-{DateTimeOffset.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}";

    public void DeleteNote(string id)
    {
        var path = GetNotePath(id);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string GetNotePath(string id)
    {
        var safeId = string.Concat(id.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'));
        if (string.IsNullOrWhiteSpace(safeId)) safeId = "note";
        return Path.Combine(NotesDirectory, $"{safeId}.txt");
    }

    private static string SafeReadText(string path)
    {
        try { return File.ReadAllText(path); }
        catch { return string.Empty; }
    }
}
