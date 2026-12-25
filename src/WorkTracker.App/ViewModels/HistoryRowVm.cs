using WorkTracker.Core;
using WorkTracker.Core.Models;

namespace WorkTracker.App.ViewModels;

public sealed class HistoryRowVm
{
    public long EntryId { get; init; }
    public long TaskId { get; init; }
    public string Date { get; init; } = "";
    public string DateGroup { get; init; } = "";
    public string Start { get; init; } = "";
    public string End { get; init; } = "";
    public string Category { get; init; } = "";
    public string Task { get; init; } = "";
    public string Project { get; init; } = "";
    public string Planned { get; init; } = "";
    public string Actual { get; init; } = "";
    public string Remarks { get; init; } = "";
    public DateTime StartUtc { get; init; }
    public DateTime EndUtc { get; init; }
    public int? PlannedMinutes { get; init; }
    public string? RemarksRaw { get; init; }
    public string? CategoryName { get; init; }
    public string? ProjectName { get; init; }

    public static HistoryRowVm From(TimeEntry e)
    {
        var s = e.StartTime.AsLocal();
        var en = (e.EndTime ?? e.StartTime).AsLocal();
        var today = DateTime.Today;
        string group;
        if (s.Date == today) group = $"{App.Loc["today"]}  ·  {s:yyyy-MM-dd}";
        else if (s.Date == today.AddDays(-1)) group = $"{App.Loc["filter_yesterday"]}  ·  {s:yyyy-MM-dd}";
        else group = s.ToString("yyyy-MM-dd (ddd)");
        return new()
        {
            EntryId = e.EntryId,
            TaskId = e.TaskId,
            Date = s.ToString("yyyy-MM-dd"),
            DateGroup = group,
            Start = s.ToString("HH:mm"),
            End = en.ToString("HH:mm"),
            Category = e.CategoryName ?? "—",
            Task = e.TaskName,
            Project = e.ProjectName ?? "—",
            Planned = e.PlannedMinutes?.ToString() ?? "—",
            Actual = Util.Hm(e.DurationSeconds),
            Remarks = e.Remarks ?? "—",
            StartUtc = e.StartTime.AsUtc(),
            EndUtc = (e.EndTime ?? e.StartTime).AsUtc(),
            PlannedMinutes = e.PlannedMinutes,
            RemarksRaw = e.Remarks,
            CategoryName = e.CategoryName,
            ProjectName = e.ProjectName
        };
    }
}
