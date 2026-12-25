using WorkTracker.Core.Models;

namespace WorkTracker.Core.Abstractions;

public interface ICategoryRepo
{
    Task<long> AddAsync(string name, string color);
    Task RenameAsync(long id, string name);
    Task DeactivateAsync(long id);
    Task<List<Category>> ListActiveAsync();
    Task<bool> NameExistsAsync(string name, long? exceptId);
}

public interface IProjectRepo
{
    Task<long> AddAsync(string name);
    Task<Project?> GetByNameAsync(string name);
    Task SetCategoryAsync(long projectId, long? categoryId);
    Task ClearCategoryAsync(long categoryId, long? exceptProjectId);
    Task RenameAsync(long id, string name);
    Task DeactivateAsync(long id);
    Task<List<Project>> ListActiveAsync();
    Task<bool> NameExistsAsync(string name, long? exceptId);
}

public interface ITaskRepo
{
    Task<TaskItem> UpsertByNameAsync(string name, long? categoryId, long? projectId, int? plannedMinutes, string? remarks);
    Task<TaskItem?> GetAsync(long id);
    Task<List<TaskItem>> ListActiveWithElapsedAsync(DateTime? forLocalDate = null);
    Task RenameAsync(long id, string name);
    Task UpdatePlannedAsync(long id, int? minutes);
    Task UpdateRemarksAsync(long id, string? remarks);
    Task UpdateAssignmentsAsync(long id, long? categoryId, long? projectId);
    Task ArchiveAsync(long id);
    Task<List<string>> SuggestAsync(int hourOfDay, int take);
}

public interface IEntryRepo
{
    Task<long> OpenAsync(long taskId, DateTime startUtc);
    Task CloseAsync(long entryId, DateTime endUtc, EntryStatus status);
    Task<TimeEntry?> GetRunningAsync();
    Task<TimeEntry?> GetByIdAsync(long id);
    Task<List<TimeEntry>> ListHistoryAsync(DateTime? fromUtc, DateTime? toUtc, string? keyword);
    Task UpdateTimesAsync(long entryId, DateTime startUtc, DateTime endUtc);
    Task UpdateTaskAsync(long entryId, long taskId);
    Task DeleteAsync(IEnumerable<long> entryIds);
    Task DeleteForRangeAsync(DateTime fromUtc, DateTime toUtc, long? taskId = null);
    Task AddManualAsync(long taskId, DateTime startUtc, DateTime endUtc);
    Task<long> TotalSecondsAsync(DateTime fromUtc, DateTime toUtc);
    Task<List<(string Day, long Sec)>> DailyAsync(DateTime fromUtc, DateTime toUtc);
    Task<List<(string Name, long Sec)>> ByCategoryAsync(DateTime fromUtc, DateTime toUtc);
    Task<List<(string Name, long Sec)>> ByProjectAsync(DateTime fromUtc, DateTime toUtc);
    Task<List<(string Name, long Sec, int? Planned)>> PlannedVsActualAsync(DateTime fromUtc, DateTime toUtc);
}

public interface ISettingsRepo
{
    Task<string?> GetAsync(string key);
    Task SetAsync(string key, string value);
}

public interface ITimerStateRepo
{
    Task<TimerStateRow?> GetAsync();
    Task SetAsync(long? taskId, long? entryId, DateTime? heartbeat);
    Task ClearAsync();
}

public interface IIdleRepo
{
    Task AddAsync(IdlePeriod p);
    Task<List<IdlePeriod>> ListUnresolvedAsync();
    Task ClassifyAsync(long id, IdleClassification c);
}
