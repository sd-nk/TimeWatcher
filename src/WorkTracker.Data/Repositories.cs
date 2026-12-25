using Dapper;
using WorkTracker.Core;
using WorkTracker.Core.Abstractions;
using WorkTracker.Core.Models;

namespace WorkTracker.Data;

public sealed class CategoryRepo(SqliteStore db) : ICategoryRepo
{
    public async Task<long> AddAsync(string name, string color)
    {
        using var c = db.Open();
        var existing = await c.QueryFirstOrDefaultAsync<Category>(
            "SELECT * FROM Categories WHERE Name=@n", new { n = name });
        if (existing is not null)
        {
            if (!existing.IsActive)
            {
                await c.ExecuteAsync("UPDATE Categories SET IsActive=1, Color=@col WHERE CategoryId=@id",
                    new { id = existing.CategoryId, col = color });
            }
            return existing.CategoryId;
        }
        return await c.ExecuteScalarAsync<long>(
            "INSERT INTO Categories(Name,Color,CreatedAt) VALUES(@n,@col,@t); SELECT last_insert_rowid();",
            new { n = name, col = color, t = DateTime.UtcNow });
    }

    public Task RenameAsync(long id, string name) =>
        Exec("UPDATE Categories SET Name=@n WHERE CategoryId=@id", new { id, n = name });

    public Task DeactivateAsync(long id) =>
        Exec("UPDATE Categories SET IsActive=0 WHERE CategoryId=@id", new { id });

    public async Task<List<Category>> ListActiveAsync()
    {
        using var c = db.Open();
        return (await c.QueryAsync<Category>("SELECT * FROM Categories WHERE IsActive=1 ORDER BY Name")).ToList();
    }

    public async Task<bool> NameExistsAsync(string name, long? exceptId)
    {
        using var c = db.Open();
        return await c.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM Categories WHERE Name=@n AND (@except IS NULL OR CategoryId<>@except)",
            new { n = name, except = exceptId }) > 0;
    }

    private async Task Exec(string sql, object p)
    {
        using var c = db.Open();
        await c.ExecuteAsync(sql, p);
    }
}

public sealed class ProjectRepo(SqliteStore db) : IProjectRepo
{
    public async Task<long> AddAsync(string name)
    {
        using var c = db.Open();
        var existing = await c.QueryFirstOrDefaultAsync<Project>(
            "SELECT * FROM Projects WHERE Name=@n", new { n = name });
        if (existing is not null)
        {
            if (!existing.IsActive)
            {
                await c.ExecuteAsync("UPDATE Projects SET IsActive=1 WHERE ProjectId=@id",
                    new { id = existing.ProjectId });
            }
            return existing.ProjectId;
        }
        return await c.ExecuteScalarAsync<long>(
            "INSERT INTO Projects(Name,CreatedAt) VALUES(@n,@t); SELECT last_insert_rowid();",
            new { n = name, t = DateTime.UtcNow });
    }

    public async Task<Project?> GetByNameAsync(string name)
    {
        using var c = db.Open();
        return await c.QueryFirstOrDefaultAsync<Project>("SELECT * FROM Projects WHERE Name=@n", new { n = name });
    }

    public Task SetCategoryAsync(long projectId, long? categoryId) =>
        Exec("UPDATE Projects SET CategoryId=@cid WHERE ProjectId=@id", new { id = projectId, cid = categoryId });

    public Task ClearCategoryAsync(long categoryId, long? exceptProjectId) =>
        Exec("UPDATE Projects SET CategoryId=NULL WHERE CategoryId=@cid AND (@except IS NULL OR ProjectId<>@except)",
            new { cid = categoryId, except = exceptProjectId });

    public Task RenameAsync(long id, string name) =>
        Exec("UPDATE Projects SET Name=@n WHERE ProjectId=@id", new { id, n = name });

    public Task DeactivateAsync(long id) =>
        Exec("UPDATE Projects SET IsActive=0 WHERE ProjectId=@id", new { id });

    public async Task<List<Project>> ListActiveAsync()
    {
        using var c = db.Open();
        return (await c.QueryAsync<Project>("""
            SELECT p.*, c.Name AS CategoryName
            FROM Projects p LEFT JOIN Categories c ON c.CategoryId = p.CategoryId
            WHERE p.IsActive=1 ORDER BY p.Name
            """)).ToList();
    }

    public async Task<bool> NameExistsAsync(string name, long? exceptId)
    {
        using var c = db.Open();
        return await c.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM Projects WHERE Name=@n AND (@except IS NULL OR ProjectId<>@except)",
            new { n = name, except = exceptId }) > 0;
    }

    private async Task Exec(string sql, object p)
    {
        using var c = db.Open();
        await c.ExecuteAsync(sql, p);
    }
}

public sealed class TaskRepo(SqliteStore db) : ITaskRepo
{
    private const string Select = """
        SELECT t.*, c.Name AS CategoryName, c.Color AS CategoryColor, p.Name AS ProjectName,
               COALESCE((SELECT SUM(DurationSeconds) FROM TimeEntries e
                         WHERE e.TaskId = t.TaskId
                           AND e.EndTime IS NOT NULL
                           AND e.StartTime >= @dayStartUtc
                           AND e.StartTime <  @dayEndUtc), 0) AS CompletedSeconds
        FROM Tasks t
        LEFT JOIN Categories c ON c.CategoryId = t.CategoryId
        LEFT JOIN Projects  p ON p.ProjectId  = t.ProjectId
        """;

    private static (DateTime dayStartUtc, DateTime dayEndUtc) TodayRangeUtc(DateTime? forLocalDate = null)
    {
        var d = (forLocalDate ?? DateTime.Now).Date;
        return (d.ToUniversalTime(), d.AddDays(1).ToUniversalTime());
    }

    public async Task<TaskItem> UpsertByNameAsync(string name, long? categoryId, long? projectId, int? planned, string? remarks)
    {
        using var c = db.Open();
        var (dayStartUtc, dayEndUtc) = TodayRangeUtc();
        var existing = await c.QueryFirstOrDefaultAsync<TaskItem>(
            Select + " WHERE t.TaskName=@n AND t.IsArchived=0", new { n = name, dayStartUtc, dayEndUtc });
        if (existing != null)
        {
            await c.ExecuteAsync("""
                UPDATE Tasks SET CategoryId=COALESCE(@cid, CategoryId), ProjectId=COALESCE(@pid, ProjectId),
                                 PlannedMinutes=COALESCE(@pm, PlannedMinutes), Remarks=COALESCE(@rm, Remarks)
                WHERE TaskId=@id
                """,
                new { id = existing.TaskId, cid = categoryId, pid = projectId, pm = planned, rm = remarks });
            return await c.QueryFirstAsync<TaskItem>(Select + " WHERE t.TaskId=@id", new { id = existing.TaskId, dayStartUtc, dayEndUtc });
        }

        var id = await c.ExecuteScalarAsync<long>(
            "INSERT INTO Tasks(TaskName,CategoryId,ProjectId,PlannedMinutes,Remarks,CreatedAt) VALUES(@n,@cid,@pid,@pm,@rm,@t); SELECT last_insert_rowid();",
            new { n = name, cid = categoryId, pid = projectId, pm = planned, rm = remarks, t = DateTime.UtcNow });
        return await c.QueryFirstAsync<TaskItem>(Select + " WHERE t.TaskId=@id", new { id, dayStartUtc, dayEndUtc });
    }

    public async Task<TaskItem?> GetAsync(long id)
    {
        using var c = db.Open();
        var (dayStartUtc, dayEndUtc) = TodayRangeUtc();
        return await c.QueryFirstOrDefaultAsync<TaskItem>(Select + " WHERE t.TaskId=@id", new { id, dayStartUtc, dayEndUtc });
    }

    public async Task<List<TaskItem>> ListActiveWithElapsedAsync(DateTime? forLocalDate = null)
    {
        using var c = db.Open();
        var (dayStartUtc, dayEndUtc) = TodayRangeUtc(forLocalDate);
        return (await c.QueryAsync<TaskItem>(Select + " WHERE t.IsArchived=0 ORDER BY t.CreatedAt DESC", new { dayStartUtc, dayEndUtc })).ToList();
    }

    public Task RenameAsync(long id, string name) =>
        Exec("UPDATE Tasks SET TaskName=@n WHERE TaskId=@id", new { id, n = name });

    public Task UpdatePlannedAsync(long id, int? m) =>
        Exec("UPDATE Tasks SET PlannedMinutes=@m WHERE TaskId=@id", new { id, m });

    public Task UpdateRemarksAsync(long id, string? r) =>
        Exec("UPDATE Tasks SET Remarks=@r WHERE TaskId=@id", new { id, r });

    public Task UpdateAssignmentsAsync(long id, long? cid, long? pid) =>
        Exec("UPDATE Tasks SET CategoryId=@cid, ProjectId=@pid WHERE TaskId=@id", new { id, cid, pid });

    public Task ArchiveAsync(long id) =>
        Exec("UPDATE Tasks SET IsArchived=1 WHERE TaskId=@id", new { id });

    public async Task<List<string>> SuggestAsync(int hourOfDay, int take)
    {
        using var c = db.Open();
        var rows = await c.QueryAsync<string>("""
            SELECT t.TaskName FROM TimeEntries e JOIN Tasks t ON t.TaskId=e.TaskId
            WHERE e.StartTime >= datetime('now','-60 days') AND t.IsArchived=0
            GROUP BY t.TaskId
            ORDER BY COUNT(*) DESC, MAX(e.StartTime) DESC LIMIT @take
            """, new { take });
        return rows.ToList();
    }

    private async Task Exec(string sql, object p)
    {
        using var c = db.Open();
        await c.ExecuteAsync(sql, p);
    }
}

public sealed class EntryRepo(SqliteStore db) : IEntryRepo
{
    private const string Join = """
        SELECT e.*, t.TaskName, t.PlannedMinutes, t.Remarks, c.Name AS CategoryName, p.Name AS ProjectName
        FROM TimeEntries e JOIN Tasks t ON t.TaskId=e.TaskId
        LEFT JOIN Categories c ON c.CategoryId=t.CategoryId
        LEFT JOIN Projects  p ON p.ProjectId =t.ProjectId
        """;

    public async Task<long> OpenAsync(long taskId, DateTime startUtc)
    {
        using var c = db.Open();
        return await c.ExecuteScalarAsync<long>("""
            INSERT INTO TimeEntries(TaskId,StartTime,EntryStatus,CreatedAt,UpdatedAt)
            VALUES(@tid,@s,0,@s,@s); SELECT last_insert_rowid();
            """,
            new { tid = taskId, s = startUtc });
    }

    public async Task CloseAsync(long entryId, DateTime endUtc, EntryStatus status)
    {
        using var c = db.Open();
        var start = await c.ExecuteScalarAsync<DateTime>("SELECT StartTime FROM TimeEntries WHERE EntryId=@id", new { id = entryId });
        var dur = Math.Max(0, (long)(endUtc.AsUtc() - start.AsUtc()).TotalSeconds);
        await c.ExecuteAsync(
            "UPDATE TimeEntries SET EndTime=@e, DurationSeconds=@d, EntryStatus=@s, UpdatedAt=@u WHERE EntryId=@id",
            new { id = entryId, e = endUtc.AsUtc(), d = dur, s = (int)status, u = DateTime.UtcNow });
    }

    public async Task<TimeEntry?> GetRunningAsync()
    {
        using var c = db.Open();
        return await c.QueryFirstOrDefaultAsync<TimeEntry>(Join + " WHERE e.EndTime IS NULL ORDER BY e.StartTime DESC LIMIT 1");
    }

    public async Task<TimeEntry?> GetByIdAsync(long id)
    {
        using var c = db.Open();
        return await c.QueryFirstOrDefaultAsync<TimeEntry>(Join + " WHERE e.EntryId=@id", new { id });
    }

    public async Task<List<TimeEntry>> ListHistoryAsync(DateTime? fromUtc, DateTime? toUtc, string? keyword)
    {
        using var c = db.Open();
        var like = $"%{keyword ?? ""}%";
        return (await c.QueryAsync<TimeEntry>("""
            SELECT e.*, t.TaskName, t.PlannedMinutes, t.Remarks, c.Name AS CategoryName, p.Name AS ProjectName
            FROM TimeEntries e JOIN Tasks t ON t.TaskId=e.TaskId
            LEFT JOIN Categories c ON c.CategoryId=t.CategoryId
            LEFT JOIN Projects  p ON p.ProjectId =t.ProjectId
            WHERE (@from IS NULL OR e.StartTime >= @from)
              AND (@to   IS NULL OR e.StartTime <  @to)
              AND (@q IS NULL OR t.TaskName LIKE @like OR IFNULL(c.Name,'') LIKE @like
                   OR IFNULL(p.Name,'') LIKE @like OR IFNULL(t.Remarks,'') LIKE @like)
            ORDER BY e.StartTime DESC
            """,
            new { from = fromUtc, to = toUtc, q = keyword, like })).ToList();
    }

    public async Task UpdateTimesAsync(long entryId, DateTime startUtc, DateTime endUtc)
    {
        using var c = db.Open();
        var dur = Math.Max(0, (long)(endUtc.AsUtc() - startUtc.AsUtc()).TotalSeconds);
        await c.ExecuteAsync("""
            UPDATE TimeEntries SET StartTime=@s, EndTime=@e,
                DurationSeconds=@d, EntryStatus=2, UpdatedAt=@u WHERE EntryId=@id
            """,
            new { id = entryId, s = startUtc.AsUtc(), e = endUtc.AsUtc(), d = dur, u = DateTime.UtcNow });
    }

    public async Task UpdateTaskAsync(long entryId, long taskId)
    {
        using var c = db.Open();
        await c.ExecuteAsync("UPDATE TimeEntries SET TaskId=@t, UpdatedAt=@u WHERE EntryId=@id",
            new { id = entryId, t = taskId, u = DateTime.UtcNow });
    }

    public async Task DeleteAsync(IEnumerable<long> ids)
    {
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync("DELETE FROM TimeEntries WHERE EntryId IN @ids", new { ids = ids.ToList() }, tx);
        tx.Commit();
    }

    public async Task DeleteForRangeAsync(DateTime fromUtc, DateTime toUtc, long? taskId = null)
    {
        using var c = db.Open();
        if (taskId is long tid)
        {
            await c.ExecuteAsync(
                "DELETE FROM TimeEntries WHERE TaskId=@tid AND StartTime >= @f AND StartTime < @t",
                new { tid, f = fromUtc.AsUtc(), t = toUtc.AsUtc() });
        }
        else
        {
            await c.ExecuteAsync(
                "DELETE FROM TimeEntries WHERE StartTime >= @f AND StartTime < @t",
                new { f = fromUtc.AsUtc(), t = toUtc.AsUtc() });
        }
    }

    public async Task AddManualAsync(long taskId, DateTime startUtc, DateTime endUtc)
    {
        using var c = db.Open();
        var dur = Math.Max(0, (long)(endUtc.AsUtc() - startUtc.AsUtc()).TotalSeconds);
        await c.ExecuteAsync("""
            INSERT INTO TimeEntries(TaskId,StartTime,EndTime,DurationSeconds,EntryStatus,CreatedAt,UpdatedAt)
            VALUES(@tid,@s,@e,@d,1,@s,@s)
            """,
            new { tid = taskId, s = startUtc.AsUtc(), e = endUtc.AsUtc(), d = dur });
    }

    public async Task<long> TotalSecondsAsync(DateTime fromUtc, DateTime toUtc)
    {
        using var c = db.Open();
        return await c.ExecuteScalarAsync<long>("""
            SELECT COALESCE(SUM(DurationSeconds),0) FROM TimeEntries
            WHERE EndTime IS NOT NULL AND StartTime >= @f AND StartTime < @t
            """,
            new { f = fromUtc, t = toUtc });
    }

    public async Task<List<(string Day, long Sec)>> DailyAsync(DateTime fromUtc, DateTime toUtc)
    {
        using var c = db.Open();
        var rows = await c.QueryAsync<(string Day, long Sec)>("""
            SELECT date(StartTime,'localtime') AS Day, COALESCE(SUM(DurationSeconds),0) AS Sec FROM TimeEntries
            WHERE EndTime IS NOT NULL AND StartTime >= @f AND StartTime < @t
            GROUP BY date(StartTime,'localtime') ORDER BY Day
            """, new { f = fromUtc, t = toUtc });
        return rows.ToList();
    }

    public Task<List<(string Name, long Sec)>> ByCategoryAsync(DateTime f, DateTime t) => GroupBy("IFNULL(c.Name,'—')", f, t);
    public Task<List<(string Name, long Sec)>> ByProjectAsync(DateTime f, DateTime t) => GroupBy("IFNULL(p.Name,'—')", f, t);

    private async Task<List<(string Name, long Sec)>> GroupBy(string expr, DateTime f, DateTime t)
    {
        using var c = db.Open();
        var rows = await c.QueryAsync<(string Name, long Sec)>($"""
            SELECT {expr} AS GroupName, COALESCE(SUM(e.DurationSeconds),0) AS Sec
            FROM TimeEntries e JOIN Tasks tk ON tk.TaskId=e.TaskId
            LEFT JOIN Categories c ON c.CategoryId=tk.CategoryId
            LEFT JOIN Projects  p ON p.ProjectId =tk.ProjectId
            WHERE e.EndTime IS NOT NULL AND e.StartTime >= @f AND e.StartTime < @t
            GROUP BY {expr} ORDER BY Sec DESC
            """, new { f, t });
        return rows.ToList();
    }

    public async Task<List<(string Name, long Sec, int? Planned)>> PlannedVsActualAsync(DateTime f, DateTime t)
    {
        using var c = db.Open();
        var rows = await c.QueryAsync<(string Name, long Sec, int? Planned)>("""
            SELECT tk.TaskName AS Name, COALESCE(SUM(e.DurationSeconds),0) AS Sec, tk.PlannedMinutes AS Planned
            FROM TimeEntries e JOIN Tasks tk ON tk.TaskId=e.TaskId
            WHERE e.EndTime IS NOT NULL AND e.StartTime >= @f AND e.StartTime < @t
            GROUP BY tk.TaskId
            """, new { f, t });
        return rows.ToList();
    }
}

public sealed class SettingsRepo(SqliteStore db) : ISettingsRepo
{
    public async Task<string?> GetAsync(string key)
    {
        using var c = db.Open();
        return await c.QueryFirstOrDefaultAsync<string?>("SELECT Value FROM AppSettings WHERE Key=@k", new { k = key });
    }

    public async Task SetAsync(string key, string value)
    {
        using var c = db.Open();
        await c.ExecuteAsync("INSERT INTO AppSettings(Key,Value) VALUES(@k,@v) ON CONFLICT(Key) DO UPDATE SET Value=@v",
            new { k = key, v = value });
    }
}

public sealed class TimerStateRepo(SqliteStore db) : ITimerStateRepo
{
    public async Task<TimerStateRow?> GetAsync()
    {
        using var c = db.Open();
        return await c.QueryFirstOrDefaultAsync<TimerStateRow>("SELECT * FROM TimerState WHERE Id=1");
    }

    public async Task SetAsync(long? taskId, long? entryId, DateTime? heartbeat)
    {
        using var c = db.Open();
        await c.ExecuteAsync("""
            INSERT INTO TimerState(Id,RunningTaskId,RunningEntryId,LastHeartbeatUtc) VALUES(1,@t,@e,@h)
            ON CONFLICT(Id) DO UPDATE SET RunningTaskId=@t, RunningEntryId=@e, LastHeartbeatUtc=@h
            """,
            new { t = taskId, e = entryId, h = heartbeat });
    }

    public async Task ClearAsync()
    {
        using var c = db.Open();
        await c.ExecuteAsync("UPDATE TimerState SET RunningTaskId=NULL, RunningEntryId=NULL WHERE Id=1");
    }
}

public sealed class IdleRepo(SqliteStore db) : IIdleRepo
{
    public async Task AddAsync(IdlePeriod p)
    {
        using var c = db.Open();
        await c.ExecuteAsync("INSERT INTO IdlePeriods(TaskId,StartTime,EndTime,Classification,CreatedAt) VALUES(@TaskId,@StartTime,@EndTime,0,@t)",
            new { p.TaskId, p.StartTime, p.EndTime, t = DateTime.UtcNow });
    }

    public async Task<List<IdlePeriod>> ListUnresolvedAsync()
    {
        using var c = db.Open();
        return (await c.QueryAsync<IdlePeriod>("SELECT * FROM IdlePeriods WHERE Classification=0")).ToList();
    }

    public async Task ClassifyAsync(long id, IdleClassification cls)
    {
        using var c = db.Open();
        await c.ExecuteAsync("UPDATE IdlePeriods SET Classification=@c WHERE IdleId=@id", new { id, c = (int)cls });
    }
}
