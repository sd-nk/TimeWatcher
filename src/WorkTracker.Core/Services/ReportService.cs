using WorkTracker.Core.Abstractions;

namespace WorkTracker.Core.Services;

public record Summary(long TodaySec, long WeekSec, long MonthSec);

public sealed class ReportService(IEntryRepo entries)
{
    private static (DateTime f, DateTime t) Today()
    {
        var d = DateTime.Now.Date;
        return (d.ToUniversalTime(), d.AddDays(1).ToUniversalTime());
    }

    private static (DateTime f, DateTime t) Week()
    {
        var d = DateTime.Now.Date;
        var off = ((int)d.DayOfWeek + 6) % 7;
        var m = d.AddDays(-off);
        return (m.ToUniversalTime(), m.AddDays(7).ToUniversalTime());
    }

    private static (DateTime f, DateTime t) Month()
    {
        var d = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
        return (d.ToUniversalTime(), d.AddMonths(1).ToUniversalTime());
    }

    public async Task<Summary> GetSummaryAsync()
    {
        var (tf, tt) = Today();
        var (wf, wt) = Week();
        var (mf, mt) = Month();
        return new Summary(
            await entries.TotalSecondsAsync(tf, tt),
            await entries.TotalSecondsAsync(wf, wt),
            await entries.TotalSecondsAsync(mf, mt));
    }

    private static (DateTime f, DateTime t) ResolveRange(DateTime? fromUtc, DateTime? toUtc) =>
        (fromUtc ?? new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc),
         toUtc ?? DateTime.UtcNow.AddDays(2));

    public Task<List<(string Day, long Sec)>> DailyAsync(int days)
    {
        var to = DateTime.Now.Date.AddDays(1).ToUniversalTime();
        return entries.DailyAsync(to.AddDays(-days), to);
    }

    public Task<List<(string Day, long Sec)>> DailyAsync(DateTime? fromUtc, DateTime? toUtc)
    {
        var (f, t) = ResolveRange(fromUtc, toUtc);
        return entries.DailyAsync(f, t);
    }

    public Task<List<(string Name, long Sec)>> ByCategoryAsync()
    {
        var (f, t) = Month();
        return entries.ByCategoryAsync(f, t);
    }

    public Task<List<(string Name, long Sec)>> ByCategoryAsync(DateTime? fromUtc, DateTime? toUtc)
    {
        var (f, t) = ResolveRange(fromUtc, toUtc);
        return entries.ByCategoryAsync(f, t);
    }

    public Task<List<(string Name, long Sec)>> ByProjectAsync()
    {
        var (f, t) = Month();
        return entries.ByProjectAsync(f, t);
    }

    public Task<List<(string Name, long Sec)>> ByProjectAsync(DateTime? fromUtc, DateTime? toUtc)
    {
        var (f, t) = ResolveRange(fromUtc, toUtc);
        return entries.ByProjectAsync(f, t);
    }

    public Task<List<(string Name, long Sec, int? Planned)>> PlannedVsActualAsync()
    {
        var (f, t) = Week();
        return entries.PlannedVsActualAsync(f, t);
    }

    public Task<List<(string Name, long Sec, int? Planned)>> PlannedVsActualAsync(DateTime? fromUtc, DateTime? toUtc)
    {
        var (f, t) = ResolveRange(fromUtc, toUtc);
        return entries.PlannedVsActualAsync(f, t);
    }
}
