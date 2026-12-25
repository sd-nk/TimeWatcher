using WorkTracker.Core.Abstractions;
using WorkTracker.Core.Models;

namespace WorkTracker.Core.Services;

public sealed class HistoryService(IEntryRepo entries, ITaskRepo tasks)
{
    public Task<List<TimeEntry>> QueryAsync(DateTime? fromUtc, DateTime? toUtc, string? keyword)
        => entries.ListHistoryAsync(fromUtc, toUtc, keyword);

    public Task<TimeEntry?> GetAsync(long id) => entries.GetByIdAsync(id);
    public Task AddManualAsync(long taskId, DateTime s, DateTime e) => entries.AddManualAsync(taskId, s, e);
    public Task DeleteAsync(IEnumerable<long> ids) => entries.DeleteAsync(ids);
    public Task DeleteForRangeAsync(DateTime fromUtc, DateTime toUtc, long? taskId = null) =>
        entries.DeleteForRangeAsync(fromUtc, toUtc, taskId);

    /// <summary>
    /// Manually sets a task's elapsed time for one local day. Existing entries of that
    /// day for this task are replaced by one manual entry of exactly targetSeconds.
    /// </summary>
    public async Task SetTaskElapsedForDayAsync(long taskId, DateTime localDate, long targetSeconds)
    {
        targetSeconds = Math.Clamp(targetSeconds, 0, 24 * 3600 - 1);
        var dayStart = localDate.Date;
        var fromUtc = dayStart.ToUniversalTime();
        var toUtc = dayStart.AddDays(1).ToUniversalTime();
        await entries.DeleteForRangeAsync(fromUtc, toUtc, taskId);
        if (targetSeconds <= 0) return;
        var start = DateTime.Now.AddSeconds(-targetSeconds);
        if (start < dayStart) start = dayStart;
        var end = start.AddSeconds(targetSeconds);
        await entries.AddManualAsync(taskId, start.ToUniversalTime(), end.ToUniversalTime());
    }

    /// <summary>Full historical correction: times, reassignment, name, category, project, planned, remarks.</summary>
    public async Task CorrectAsync(long entryId, long taskId, DateTime s, DateTime e,
        string? taskName, long? categoryId, long? projectId, int? planned, string? remarks)
    {
        await entries.UpdateTaskAsync(entryId, taskId);
        await entries.UpdateTimesAsync(entryId, s, e);
        if (!string.IsNullOrWhiteSpace(taskName)) await tasks.RenameAsync(taskId, taskName);
        await tasks.UpdateAssignmentsAsync(taskId, categoryId, projectId);
        await tasks.UpdatePlannedAsync(taskId, planned);
        await tasks.UpdateRemarksAsync(taskId, remarks);
    }
}
