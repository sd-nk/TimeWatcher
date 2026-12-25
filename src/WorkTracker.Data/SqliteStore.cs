using Dapper;
using Microsoft.Data.Sqlite;

namespace WorkTracker.Data;

/// <summary>
/// SQLite is the permanent database. CSV/Excel export is optional; the app never
/// depends on CSV for storage or retrieval.
/// </summary>
public sealed class SqliteStore
{
    public string DbPath { get; }

    public SqliteStore(string? overridePath = null)
    {
        if (overridePath is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(overridePath)!);
            DbPath = overridePath;
        }
        else
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorkTracker");
            Directory.CreateDirectory(dir);
            DbPath = Path.Combine(dir, "work_tracker.db");
        }
    }

    public SqliteConnection Open()
    {
        var conn = new SqliteConnection($"Data Source={DbPath}");
        conn.Open();
        conn.Execute("PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;");
        return conn;
    }

    public void Checkpoint()
    {
        using var conn = Open();
        conn.Execute("PRAGMA wal_checkpoint(TRUNCATE);");
    }

    /// <summary>Creates a consistent, self-contained SQLite backup file using SQLite's online backup API.</summary>
    public string BackupTo(string dstPath)
    {
        var parent = Path.GetDirectoryName(dstPath);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        if (File.Exists(dstPath)) File.Delete(dstPath);

        using var src = Open();
        using var dst = new SqliteConnection($"Data Source={dstPath};Pooling=False");
        dst.Open();
        src.BackupDatabase(dst);
        dst.Close();
        return dstPath;
    }

    /// <summary>Restores the live database from a backup file atomically via SQLite's online backup API (no restart required).</summary>
    public void RestoreFrom(string srcPath)
    {
        if (!File.Exists(srcPath)) throw new FileNotFoundException("Backup file not found.", srcPath);

        // Validate it is a valid SQLite database before overwriting the live DB
        using var src = new SqliteConnection($"Data Source={srcPath};Mode=ReadOnly;Pooling=False");
        src.Open();
        var hasTables = src.ExecuteScalar<long>("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Tasks'");
        if (hasTables == 0)
            throw new InvalidOperationException("The selected file is not a valid Work Tracker backup database.");

        using var dst = Open();
        src.BackupDatabase(dst);
        dst.Execute("PRAGMA wal_checkpoint(TRUNCATE);");
        src.Close();
        dst.Close();
        SqliteConnection.ClearAllPools();
    }

    private const int CurrentVersion = 2;

    private static readonly string[] Scripts =
    {
        """
        CREATE TABLE SchemaVersion (version INTEGER NOT NULL);
        INSERT INTO SchemaVersion VALUES (0);

        CREATE TABLE Categories (
            CategoryId INTEGER PRIMARY KEY AUTOINCREMENT,
            Name       TEXT NOT NULL UNIQUE,
            Color      TEXT,
            CreatedAt  TEXT NOT NULL,
            IsActive   INTEGER NOT NULL DEFAULT 1
        );

        CREATE TABLE Projects (
            ProjectId INTEGER PRIMARY KEY AUTOINCREMENT,
            Name      TEXT NOT NULL UNIQUE,
            CreatedAt TEXT NOT NULL,
            IsActive  INTEGER NOT NULL DEFAULT 1
        );

        CREATE TABLE Tasks (
            TaskId         INTEGER PRIMARY KEY AUTOINCREMENT,
            TaskName       TEXT NOT NULL,
            CategoryId     INTEGER NULL REFERENCES Categories(CategoryId),
            ProjectId      INTEGER NULL REFERENCES Projects(ProjectId),
            PlannedMinutes INTEGER NULL,
            Remarks        TEXT NULL,
            CreatedAt      TEXT NOT NULL,
            IsArchived     INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE TimeEntries (
            EntryId         INTEGER PRIMARY KEY AUTOINCREMENT,
            TaskId          INTEGER NOT NULL REFERENCES Tasks(TaskId),
            StartTime       TEXT NOT NULL,
            EndTime         TEXT NULL,
            DurationSeconds INTEGER NOT NULL DEFAULT 0,
            EntryStatus     INTEGER NOT NULL,
            CreatedAt       TEXT NOT NULL,
            UpdatedAt       TEXT NOT NULL
        );

        CREATE TABLE IdlePeriods (
            IdleId         INTEGER PRIMARY KEY AUTOINCREMENT,
            TaskId         INTEGER NULL REFERENCES Tasks(TaskId),
            StartTime      TEXT NOT NULL,
            EndTime        TEXT NOT NULL,
            Classification INTEGER NOT NULL DEFAULT 0,
            CreatedAt      TEXT NOT NULL
        );

        CREATE TABLE AppSettings (Key TEXT PRIMARY KEY, Value TEXT NOT NULL);

        CREATE TABLE TimerState (
            Id               INTEGER PRIMARY KEY CHECK (Id = 1),
            RunningTaskId    INTEGER NULL,
            RunningEntryId   INTEGER NULL,
            LastHeartbeatUtc TEXT NULL
        );

        CREATE INDEX IX_Entries_Task  ON TimeEntries(TaskId);
        CREATE INDEX IX_Entries_Start ON TimeEntries(StartTime);
        CREATE INDEX IX_Tasks_Name    ON Tasks(TaskName);
        """,
        // v2: link a project to a work category (one pair). Either side may be empty.
        """
        ALTER TABLE Projects ADD COLUMN CategoryId INTEGER NULL REFERENCES Categories(CategoryId);
        CREATE INDEX IX_Projects_Category ON Projects(CategoryId);
        """
    };

    public void Migrate()
    {
        using var conn = Open();
        conn.Execute("PRAGMA journal_mode = WAL; PRAGMA synchronous = NORMAL;");
        var has = conn.ExecuteScalar<long?>("SELECT COUNT(*) FROM sqlite_master WHERE name='SchemaVersion'") ?? 0;
        var version = has == 0 ? 0 : conn.ExecuteScalar<int?>("SELECT version FROM SchemaVersion") ?? 0;
        for (var i = version; i < CurrentVersion; i++)
        {
            using var tx = conn.BeginTransaction();
            conn.Execute(Scripts[i], transaction: tx);
            conn.Execute("UPDATE SchemaVersion SET version = @v", new { v = i + 1 }, tx);
            tx.Commit();
        }
    }
}
