using Microsoft.Data.Sqlite;

namespace IslandDesk.Storage;

public sealed record TaskItem(
    Guid Id,
    string Title,
    bool IsDone,
    DateTimeOffset? DueAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SnoozedUntil);

public sealed class SqliteTaskStore
{
    private readonly string _connectionString;

    public SqliteTaskStore(string? baseDirectory = null)
    {
        var root = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IslandDesk");
        Directory.CreateDirectory(root);
        var dbPath = Path.Combine(root, "islanddesk.db");
        _connectionString = new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString();
        EnsureSchema();
    }

    private void EnsureSchema()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Tasks (
                Id TEXT PRIMARY KEY,
                Title TEXT NOT NULL,
                IsDone INTEGER NOT NULL,
                DueAt TEXT NULL,
                CreatedAt TEXT NOT NULL,
                SnoozedUntil TEXT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<TaskItem> GetAll()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Title, IsDone, DueAt, CreatedAt, SnoozedUntil FROM Tasks ORDER BY IsDone ASC, CreatedAt DESC;";
        using var reader = cmd.ExecuteReader();
        var results = new List<TaskItem>();
        while (reader.Read())
        {
            results.Add(new TaskItem(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                reader.GetInt32(2) != 0,
                reader.IsDBNull(3) ? null : DateTimeOffset.Parse(reader.GetString(3)),
                DateTimeOffset.Parse(reader.GetString(4)),
                reader.IsDBNull(5) ? null : DateTimeOffset.Parse(reader.GetString(5))));
        }

        return results;
    }

    public TaskItem Add(string title, DateTimeOffset? dueAt = null)
    {
        var item = new TaskItem(Guid.NewGuid(), title.Trim(), false, dueAt, DateTimeOffset.UtcNow, null);
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Tasks (Id, Title, IsDone, DueAt, CreatedAt, SnoozedUntil)
            VALUES ($id, $title, 0, $dueAt, $createdAt, NULL);
            """;
        cmd.Parameters.AddWithValue("$id", item.Id.ToString());
        cmd.Parameters.AddWithValue("$title", item.Title);
        cmd.Parameters.AddWithValue("$dueAt", item.DueAt?.ToString("O") ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$createdAt", item.CreatedAt.ToString("O"));
        cmd.ExecuteNonQuery();
        return item;
    }

    public void SetDone(Guid id, bool isDone)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Tasks SET IsDone = $done WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$done", isDone ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    public void Snooze(Guid id, TimeSpan duration)
    {
        var until = DateTimeOffset.UtcNow + duration;
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Tasks SET SnoozedUntil = $until, DueAt = $until WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$until", until.ToString("O"));
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Tasks WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    public void ClearDone()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Tasks WHERE IsDone = 1;";
        cmd.ExecuteNonQuery();
    }
}
