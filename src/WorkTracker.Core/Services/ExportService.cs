using System.Text;
using WorkTracker.Core.Abstractions;

namespace WorkTracker.Core.Services;

public sealed class ExportService(IEntryRepo entries)
{
    /// <summary>UTF-8 with BOM -> opens correctly in Japanese Excel. Never modifies the database.</summary>
    public async Task<string> ExportCsvAsync(DateTime? fromUtc, DateTime? toUtc, string filePath)
    {
        var rows = await entries.ListHistoryAsync(fromUtc, toUtc, null);
        var sb = new StringBuilder();
        sb.AppendLine("Date,Start Time,End Time,Category,Job / Task,Project,Planned Time,Actual Time,Remarks");
        foreach (var e in rows)
        {
            var s = e.StartTime.AsLocal();
            var en = e.EndTime?.AsLocal() ?? s;
            var ts = TimeSpan.FromSeconds(e.DurationSeconds);
            sb.AppendLine(string.Join(',',
                s.ToString("yyyy-MM-dd"),
                s.ToString("HH:mm"),
                en.ToString("HH:mm"),
                Esc(e.CategoryName),
                Esc(e.TaskName),
                Esc(e.ProjectName),
                e.PlannedMinutes?.ToString() ?? "",
                $"{(int)ts.TotalHours:00}:{ts.Minutes:00}",
                Esc(e.Remarks)));
        }
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        return filePath;
    }

    private static string Esc(string? v) => v is null ? "" : $"\"{v.Replace("\"", "\"\"")}\"";
}
