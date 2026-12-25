namespace WorkTracker.Core.Models;

public enum EntryStatus { Running = 0, Completed = 1, Corrected = 2 }
public enum IdleClassification { Unresolved = 0, Break = 1, MeetingOutside = 2, WasWorking = 3 }

public class Category
{
    public long CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string? Color { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Project
{
    public long ProjectId { get; set; }
    public string Name { get; set; } = "";
    public long? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; } = true;
}

public class TaskItem
{
    public long TaskId { get; set; }
    public string TaskName { get; set; } = "";
    public long? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? CategoryColor { get; set; }
    public long? ProjectId { get; set; }
    public string? ProjectName { get; set; }
    public int? PlannedMinutes { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsArchived { get; set; }
    public long CompletedSeconds { get; set; }
}

public class TimeEntry
{
    public long EntryId { get; set; }
    public long TaskId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public long DurationSeconds { get; set; }
    public EntryStatus EntryStatus { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string TaskName { get; set; } = "";
    public string? CategoryName { get; set; }
    public string? ProjectName { get; set; }
    public int? PlannedMinutes { get; set; }
    public string? Remarks { get; set; }
}

public class IdlePeriod
{
    public long IdleId { get; set; }
    public long? TaskId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public IdleClassification Classification { get; set; }
}

public class TimerStateRow
{
    public long? RunningTaskId { get; set; }
    public long? RunningEntryId { get; set; }
    public DateTime? LastHeartbeatUtc { get; set; }
}
