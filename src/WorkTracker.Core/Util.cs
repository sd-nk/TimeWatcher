namespace WorkTracker.Core;

public static class Util
{
    /// <summary>
    /// All timestamps are stored as UTC. Dapper reads them back Kind=Unspecified; normalize here.
    /// </summary>
    public static DateTime AsUtc(this DateTime d) =>
        d.Kind == DateTimeKind.Utc ? d : DateTime.SpecifyKind(d, DateTimeKind.Utc);

    public static DateTime AsLocal(this DateTime d) => d.AsUtc().ToLocalTime();

    public static string Hm(long seconds)
    {
        var ts = TimeSpan.FromSeconds(seconds);
        return $"{(int)ts.TotalHours}h {ts.Minutes:00}m";
    }

    public static string Hms(TimeSpan ts) =>
        $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}";
}
