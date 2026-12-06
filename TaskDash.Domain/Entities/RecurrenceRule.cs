using System;

namespace TaskDash.Domain.Entities;

public class RecurrenceRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public TaskItem Task { get; set; } = null!;

    public RecurrenceType Type { get; set; } = RecurrenceType.Daily;

    /// <summary>Every N days / weeks / months. Default 1.</summary>
    public int Interval { get; set; } = 1;

    /// <summary>
    /// Comma-separated day-of-week numbers for Weekly rules.
    /// 0 = Sunday … 6 = Saturday. Example: "1,3,5" = Mon, Wed, Fri.
    /// </summary>
    public string? DaysOfWeek { get; set; }

    /// <summary>
    /// For Monthly rules when MonthlyMode == DayOfMonth.
    /// 1–31. If the month is shorter, the last day of the month is used.
    /// </summary>
    public int? DayOfMonth { get; set; }

    /// <summary>
    /// How a monthly recurrence is calculated.
    /// </summary>
    public MonthlyRecurrenceMode MonthlyMode { get; set; } = MonthlyRecurrenceMode.DayOfMonth;

    /// <summary>
    /// When MonthlyMode == LastWeekday: which weekday (0=Sun … 6=Sat)
    /// e.g. Last Sunday of every month.
    /// </summary>
    public int? Weekday { get; set; }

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

public enum MonthlyRecurrenceMode
{
    /// <summary>On a fixed day number (1–31).</summary>
    DayOfMonth = 0,

    /// <summary>On the last occurrence of a given weekday in the month.</summary>
    LastWeekday = 1
}
