using WorkTracker.Core.Abstractions;
using WorkTracker.Core.Models;

namespace WorkTracker.Core.Services;

/// <summary>
/// Single running timer. Elapsed time is ALWAYS derived from timestamps, never a UI counter.
/// Start B while A runs -> A pauses, B runs. Resume restores accumulated time (sessions sum).
/// </summary>
public sealed class TimerService(ITaskRepo tasks, IEntryRepo entries, ITimerStateRepo state)
{
    public long? RunningTaskId { get; private set; }
    public DateTime? RunningStartUtc { get; private set; }
    public event Action? Changed;

    public TimeSpan Elapsed => RunningStartUtc is null ? TimeSpan.Zero : DateTime.UtcNow - RunningStartUtc.Value;
    public bool IsRunning => RunningStartUtc is not null;

    public Task StartAsync(long taskId) => StartAtAsync(taskId, DateTime.UtcNow);

    public async Task StartAtAsync(long taskId, DateTime startUtc)
    {
        if (RunningTaskId == taskId) return;
        if (IsRunning) await PauseAtAsync(startUtc);
        var start = startUtc.AsUtc();
        var entryId = await entries.OpenAsync(taskId, start);
        await state.SetAsync(taskId, entryId, start);
        RunningTaskId = taskId;
        RunningStartUtc = start;
        Changed?.Invoke();
    }

    public Task PauseAsync() => PauseAtAsync(DateTime.UtcNow);

    public async Task PauseAtAsync(DateTime endUtc)
    {
        if (!IsRunning) return;
        var nowUtc = endUtc.AsUtc();
        await RolloverIfMidnightAsync(nowUtc);
        var st = await state.GetAsync();
        if (st?.RunningEntryId is long id)
        {
            await entries.CloseAsync(id, nowUtc, EntryStatus.Completed);
        }
        await state.SetAsync(null, null, null);
        RunningTaskId = null;
        RunningStartUtc = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// If a running session crossed local midnight (e.g. 23:59 -> 00:00+), closes the previous
    /// day's entry at exact local midnight (00:00:00) and opens a fresh entry for today starting
    /// at today's 00:00:00 so both days record exact, non-overlapping durations.
    /// </summary>
    public async Task<bool> RolloverIfMidnightAsync(DateTime? nowUtcOverride = null)
    {
        if (!IsRunning || RunningTaskId is not long taskId || RunningStartUtc is not DateTime startUtc)
            return false;

        var nowUtc = (nowUtcOverride ?? DateTime.UtcNow).AsUtc();
        var startLocal = startUtc.AsLocal();
        var nowLocal = nowUtc.AsLocal();
        if (startLocal.Date >= nowLocal.Date) return false;

        // End previous day's entry at exact midnight (00:00:00 of the next local day)
        var prevDayEndUtc = startLocal.Date.AddDays(1).ToUniversalTime();
        // Start today's entry at exact 00:00:00 of the current local day
        var todayStartUtc = nowLocal.Date.ToUniversalTime();

        var st = await state.GetAsync();
        if (st?.RunningEntryId is long oldEntryId)
        {
            await entries.CloseAsync(oldEntryId, prevDayEndUtc, EntryStatus.Completed);
        }

        var newEntryId = await entries.OpenAsync(taskId, todayStartUtc);
        await state.SetAsync(taskId, newEntryId, nowUtc);
        RunningStartUtc = todayStartUtc;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Called ~every 30 s while running so a crash doesn't lose more than 30 s.</summary>
    public async Task HeartbeatAsync()
    {
        if (!IsRunning) return;
        await RolloverIfMidnightAsync();
        var st = await state.GetAsync();
        await state.SetAsync(RunningTaskId, st?.RunningEntryId, DateTime.UtcNow);
    }

    /// <summary>Crash recovery: close the orphaned session at the last heartbeat, then restore the task as active.</summary>
    public async Task RecoverAsync()
    {
        var st = await state.GetAsync();
        if (st?.RunningEntryId is null && st?.RunningTaskId is null) return;
        if (st.RunningEntryId is long entryId)
        {
            var entry = await entries.GetByIdAsync(entryId);
            if (entry is { EndTime: null })
            {
                await entries.CloseAsync(entryId, (st.LastHeartbeatUtc ?? entry.StartTime).AsUtc(), EntryStatus.Completed);
            }
        }
        if (st.RunningTaskId is long taskId && await tasks.GetAsync(taskId) is { IsArchived: false })
        {
            await StartAsync(taskId);
        }
        else
        {
            await state.ClearAsync();
        }
    }

    /// <summary>Forgotten-timer protection: a session older than maxHours is flagged for user correction.</summary>
    public async Task<TimeEntry?> DetectForgottenAsync(int maxHours)
    {
        if (!IsRunning) return null;
        var st = await state.GetAsync();
        if (st?.RunningEntryId is long id)
        {
            var e = await entries.GetByIdAsync(id);
            if (e != null && DateTime.UtcNow - e.StartTime.AsUtc() > TimeSpan.FromHours(maxHours)) return e;
        }
        return null;
    }

    public async Task CorrectRunningAsync(DateTime endUtc)
    {
        var st = await state.GetAsync();
        if (st?.RunningEntryId is long id) await entries.CloseAsync(id, endUtc, EntryStatus.Corrected);
        await state.SetAsync(null, null, null);
        RunningTaskId = null;
        RunningStartUtc = null;
        Changed?.Invoke();
    }

    public Task<TimerStateRow?> StateSnapshotAsync() => state.GetAsync();

    public async Task CloseRunningAtAsync(DateTime endUtc)
    {
        var st = await state.GetAsync();
        if (st?.RunningEntryId is long id) await entries.CloseAsync(id, endUtc, EntryStatus.Completed);
        await state.SetAsync(null, null, null);
    }

    public void MarkPaused()
    {
        RunningTaskId = null;
        RunningStartUtc = null;
        Changed?.Invoke();
    }
}
