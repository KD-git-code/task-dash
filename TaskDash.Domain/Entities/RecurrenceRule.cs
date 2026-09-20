using System;

namespace TaskDash.Domain.Entities;

public class RecurrenceRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public TaskItem Task { get; set; } = null!;
    public RecurrenceType Type { get; set; } = RecurrenceType.Daily;
    public int Interval { get; set; } = 1; // every N days/weeks etc
    public string? DaysOfWeek { get; set; } // e.g. "1,3,5" for Mon,Wed,Fri (0=Sun)
    public int? DayOfMonth { get; set; }
    public DateTime? EndDate { get; set; }
    public int? MaxOccurrences { get; set; }
}

public enum RecurrenceType
{
    Daily,
    Weekly,
    Monthly,
    Custom
}
