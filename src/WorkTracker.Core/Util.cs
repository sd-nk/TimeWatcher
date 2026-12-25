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

    /// <summary>
    /// Parses a manual elapsed input: "h:mm:ss", "h:mm" or plain minutes ("45").
    /// Returns false when the text is not a valid duration.
    /// </summary>
    public static bool TryParseElapsed(string? text, out long seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim().Replace('：', ':');
        var parts = t.Split(':');
        if (parts.Length is < 1 or > 3) return false;
        var values = new long[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var p = parts[i].Trim();
            if (p.Length == 0 || !p.All(char.IsDigit) || !long.TryParse(p, out var v)) return false;
            values[i] = v;
        }
        switch (values.Length)
        {
            case 1:
                seconds = values[0] * 60;
                break;
            case 2:
                if (values[1] >= 60) return false;
                seconds = values[0] * 3600 + values[1] * 60;
                break;
            default:
                if (values[1] >= 60 || values[2] >= 60) return false;
                seconds = values[0] * 3600 + values[1] * 60 + values[2];
                break;
        }
        return true;
    }
}
