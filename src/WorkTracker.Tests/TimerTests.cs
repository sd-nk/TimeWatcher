using WorkTracker.Core;
using WorkTracker.Core.Services;
using WorkTracker.Data;
using Xunit;

namespace WorkTracker.Tests;

public sealed class TimerTests : IDisposable
{
    private readonly SqliteStore _db = new(Path.Combine(Path.GetTempPath(), $"wt_{Guid.NewGuid():N}.db"));
    private readonly TaskRepo _tasks;
    private readonly EntryRepo _entries;
    private readonly TimerStateRepo _state;
    private readonly TimerService _timer;

    public TimerTests()
    {
        _db.Migrate();
        _tasks = new TaskRepo(_db);
        _entries = new EntryRepo(_db);
        _state = new TimerStateRepo(_db);
        _timer = new TimerService(_tasks, _entries, _state);
    }

    [Fact]
    public async Task StartingB_PausesA_AndPreservesAccumulatedTime()
    {
        var a = await _tasks.UpsertByNameAsync("A", null, null, null, null);
        var b = await _tasks.UpsertByNameAsync("B", null, null, null, null);

        await _timer.StartAsync(a.TaskId);
        await Task.Delay(1100);
        await _timer.StartAsync(b.TaskId);

        Assert.Equal(b.TaskId, _timer.RunningTaskId);
        var closed = (await _entries.ListHistoryAsync(null, null, null))
            .First(e => e.TaskId == a.TaskId);
        Assert.NotNull(closed.EndTime);
        Assert.True(closed.DurationSeconds >= 1);

        // Resume A -> no duplicate task definition, accumulated time preserved.
        await _timer.StartAsync(a.TaskId);
        Assert.Single((await _tasks.ListActiveWithElapsedAsync()).Where(t => t.TaskName == "A"));
    }

    [Fact]
    public async Task Recovery_ClosesOrphanAtHeartbeat_AndRestoresActiveTask()
    {
        var t = await _tasks.UpsertByNameAsync("Crashed", null, null, null, null);
        var start = DateTime.UtcNow.AddHours(-2);
        var heartbeat = DateTime.UtcNow.AddHours(-1);
        var entryId = await _entries.OpenAsync(t.TaskId, start);
        await _state.SetAsync(t.TaskId, entryId, heartbeat);

        await _timer.RecoverAsync();

        var orphan = await _entries.GetByIdAsync(entryId);
        Assert.NotNull(orphan!.EndTime);
        Assert.Equal(heartbeat, orphan.EndTime!.Value, TimeSpan.FromSeconds(1));
        Assert.True(_timer.IsRunning);
        Assert.Equal(t.TaskId, _timer.RunningTaskId);
    }

    [Fact]
    public async Task MidnightRollover_SplitsRunningSessionExactlyAtMidnight_AndResetsNewDayElapsed()
    {
        var t = await _tasks.UpsertByNameAsync("Overnight", null, null, 60, null);
        var day1 = new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Local);
        var day2 = day1.AddDays(1);
        var start2359Utc = day1.AddHours(23).AddMinutes(59).ToUniversalTime();
        var at0001Utc = day2.AddMinutes(1).ToUniversalTime();

        await _timer.StartAtAsync(t.TaskId, start2359Utc);
        var rolled = await _timer.RolloverIfMidnightAsync(at0001Utc);
        Assert.True(rolled);

        // Pause at 00:01 on Day 2 -> Day 1 has 60s (23:59->00:00), Day 2 has 60s (00:00->00:01)
        await _timer.PauseAtAsync(at0001Utc);

        var day1Tasks = await _tasks.ListActiveWithElapsedAsync(day1);
        var day2Tasks = await _tasks.ListActiveWithElapsedAsync(day2);
        Assert.Equal(60, day1Tasks.Single(x => x.TaskId == t.TaskId).CompletedSeconds);
        Assert.Equal(60, day2Tasks.Single(x => x.TaskId == t.TaskId).CompletedSeconds);
    }

    [Fact]
    public async Task NewDay_ResetsCompletedElapsedToZero_WhilePreservingPreviousDayHistory()
    {
        var t = await _tasks.UpsertByNameAsync("DailyTask", null, null, 60, null);
        var yesterday = DateTime.Now.Date.AddDays(-1);
        var yStartUtc = yesterday.AddHours(10).ToUniversalTime();
        var yEndUtc = yesterday.AddHours(10).AddMinutes(30).ToUniversalTime();
        await _entries.AddManualAsync(t.TaskId, yStartUtc, yEndUtc);

        var todayRows = await _tasks.ListActiveWithElapsedAsync();
        var yesterdayRows = await _tasks.ListActiveWithElapsedAsync(yesterday);

        Assert.Equal(0, todayRows.Single(x => x.TaskId == t.TaskId).CompletedSeconds);
        Assert.Equal(1800, yesterdayRows.Single(x => x.TaskId == t.TaskId).CompletedSeconds);
    }

    [Fact]
    public async Task ResetToday_ClearsOnlyTodayEntries_PreservesPreviousDays()
    {
        var a = await _tasks.UpsertByNameAsync("TaskA", null, null, 60, null);
        var b = await _tasks.UpsertByNameAsync("TaskB", null, null, 60, null);

        var today = DateTime.Now.Date;
        var yesterday = today.AddDays(-1);
        var todayStartUtc = today.ToUniversalTime();
        var todayEndUtc = today.AddDays(1).ToUniversalTime();

        // Previous day entries for both A and B
        await _entries.AddManualAsync(a.TaskId, yesterday.AddHours(9).ToUniversalTime(), yesterday.AddHours(10).ToUniversalTime());
        await _entries.AddManualAsync(b.TaskId, yesterday.AddHours(11).ToUniversalTime(), yesterday.AddHours(12).ToUniversalTime());

        // Today entries for both A and B
        await _entries.AddManualAsync(a.TaskId, today.AddHours(1).ToUniversalTime(), today.AddHours(1).AddMinutes(20).ToUniversalTime());
        await _entries.AddManualAsync(b.TaskId, today.AddHours(2).ToUniversalTime(), today.AddHours(2).AddMinutes(15).ToUniversalTime());

        // 1. Single-task reset on TaskA -> only TaskA today becomes 0; TaskB today and yesterday's A & B stay intact
        await _entries.DeleteForRangeAsync(todayStartUtc, todayEndUtc, a.TaskId);
        Assert.Equal(0, (await _tasks.ListActiveWithElapsedAsync(today)).Single(x => x.TaskId == a.TaskId).CompletedSeconds);
        Assert.Equal(900, (await _tasks.ListActiveWithElapsedAsync(today)).Single(x => x.TaskId == b.TaskId).CompletedSeconds);
        Assert.Equal(3600, (await _tasks.ListActiveWithElapsedAsync(yesterday)).Single(x => x.TaskId == a.TaskId).CompletedSeconds);

        // 2. Reset All -> all today entries become 0; yesterday's A & B stay intact
        await _entries.DeleteForRangeAsync(todayStartUtc, todayEndUtc);
        Assert.Equal(0, (await _tasks.ListActiveWithElapsedAsync(today)).Single(x => x.TaskId == b.TaskId).CompletedSeconds);
        Assert.Equal(3600, (await _tasks.ListActiveWithElapsedAsync(yesterday)).Single(x => x.TaskId == a.TaskId).CompletedSeconds);
        Assert.Equal(3600, (await _tasks.ListActiveWithElapsedAsync(yesterday)).Single(x => x.TaskId == b.TaskId).CompletedSeconds);
    }

    [Theory]
    [InlineData("1:30:00", 5400)]
    [InlineData("0:45", 2700)]
    [InlineData("90", 5400)]
    [InlineData("45", 2700)]
    [InlineData("2:00", 7200)]
    public void TryParseElapsed_AcceptsValidFormats(string text, long expected)
    {
        Assert.True(Util.TryParseElapsed(text, out var seconds));
        Assert.Equal(expected, seconds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1:99:00")]
    [InlineData("1:2:3:4")]
    [InlineData("-5")]
    public void TryParseElapsed_RejectsInvalidText(string text)
    {
        Assert.False(Util.TryParseElapsed(text, out _));
    }

    [Fact]
    public async Task SetTaskElapsedForDay_ReplacesOnlyThatTaskAndDay()
    {
        var a = await _tasks.UpsertByNameAsync("ManualA", null, null, null, null);
        var b = await _tasks.UpsertByNameAsync("ManualB", null, null, null, null);
        var today = DateTime.Now.Date;
        var yesterday = today.AddDays(-1);
        var history = new HistoryService(_entries, _tasks);

        await _entries.AddManualAsync(a.TaskId, today.AddHours(1).ToUniversalTime(), today.AddHours(1).AddMinutes(10).ToUniversalTime());
        await _entries.AddManualAsync(a.TaskId, yesterday.AddHours(9).ToUniversalTime(), yesterday.AddHours(10).ToUniversalTime());
        await _entries.AddManualAsync(b.TaskId, today.AddHours(2).ToUniversalTime(), today.AddHours(2).AddMinutes(5).ToUniversalTime());

        await history.SetTaskElapsedForDayAsync(a.TaskId, today, 5400);

        Assert.Equal(5400, (await _tasks.ListActiveWithElapsedAsync(today)).Single(x => x.TaskId == a.TaskId).CompletedSeconds);
        Assert.Equal(300, (await _tasks.ListActiveWithElapsedAsync(today)).Single(x => x.TaskId == b.TaskId).CompletedSeconds);
        Assert.Equal(3600, (await _tasks.ListActiveWithElapsedAsync(yesterday)).Single(x => x.TaskId == a.TaskId).CompletedSeconds);

        await history.SetTaskElapsedForDayAsync(a.TaskId, today, 0);
        Assert.Equal(0, (await _tasks.ListActiveWithElapsedAsync(today)).Single(x => x.TaskId == a.TaskId).CompletedSeconds);
    }

    public void Dispose()
    {
        try { File.Delete(_db.DbPath); } catch { }
    }
}
