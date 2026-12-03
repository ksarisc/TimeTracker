using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TimeTracker;

/// <summary>One timed section of a task. EndedUtc is null while it is running.</summary>
public record TaskEntry(long Id, string Name, DateTime StartedUtc, DateTime? EndedUtc)
{
    public bool IsRunning => EndedUtc is null;
    public double Minutes => ((EndedUtc ?? DateTime.UtcNow) - StartedUtc).TotalMinutes;
}

public class Database
{
    private readonly string _connectionString;

    public Database()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TimeTracker");
        _ = Directory.CreateDirectory(folder);
        _connectionString = $"Data Source={Path.Combine(folder, "tasks.db")}";

        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS task_entries (
                id         INTEGER PRIMARY KEY AUTOINCREMENT,
                name       TEXT NOT NULL,
                started_at TEXT NOT NULL,
                ended_at   TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_task_entries_name ON task_entries(name);
            """;
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private static string Stamp(DateTime utc) => utc.ToString("o", CultureInfo.InvariantCulture);

    private static DateTime Parse(string s) =>
        DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    /// <summary>Stops any running entry, then starts a new one. Done atomically.</summary>
    public void SwitchTo(string name)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var now = Stamp(DateTime.UtcNow);

        using (var stop = conn.CreateCommand())
        {
            stop.Transaction = tx;
            stop.CommandText = "UPDATE task_entries SET ended_at = $now WHERE ended_at IS NULL";
            stop.Parameters.AddWithValue("$now", now);
            stop.ExecuteNonQuery();
        }

        using (var start = conn.CreateCommand())
        {
            start.Transaction = tx;
            start.CommandText = "INSERT INTO task_entries (name, started_at) VALUES ($name, $now)";
            start.Parameters.AddWithValue("$name", name);
            start.Parameters.AddWithValue("$now", now);
            start.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public void StopActive()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE task_entries SET ended_at = $now WHERE ended_at IS NULL";
        cmd.Parameters.AddWithValue("$now", Stamp(DateTime.UtcNow));
        cmd.ExecuteNonQuery();
    }

    public TaskEntry? GetActive() => Query("WHERE ended_at IS NULL ORDER BY id DESC LIMIT 1").FirstOrDefault();

    public List<TaskEntry> GetRecent(int limit = 200) =>
        Query($"ORDER BY id DESC LIMIT {limit}");

    /// <summary>Total minutes across all sections of the named task (including a running one).</summary>
    public double GetTotalMinutes(string name)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, started_at, ended_at FROM task_entries WHERE name = $name COLLATE NOCASE";
        cmd.Parameters.AddWithValue("$name", name);
        return Read(cmd).Sum(e => e.Minutes);
    }

    private List<TaskEntry> Query(string tail)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, started_at, ended_at FROM task_entries " + tail;
        return Read(cmd);
    }

    private static List<TaskEntry> Read(SqliteCommand cmd)
    {
        var list = new List<TaskEntry>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new TaskEntry(
                r.GetInt64(0),
                r.GetString(1),
                Parse(r.GetString(2)),
                r.IsDBNull(3) ? null : Parse(r.GetString(3))));
        }
        return list;
    }
}
