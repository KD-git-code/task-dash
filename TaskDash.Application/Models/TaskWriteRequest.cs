using TaskDash.Domain.Entities;

namespace TaskDash.Application.Models;

/// <summary>
/// UI / API write model for create &amp; update. Views map controls here; Application validates and maps to entities.
/// </summary>
public class TaskWriteRequest
{
    public Guid? Id { get; set; }
    public string Title { get; set; } = "";
    public string? Notes { get; set; }
    public TaskType Type { get; set; } = TaskType.OneTime;
    public Priority Priority { get; set; } = Priority.Normal;
    public Guid? CategoryId { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? Deadline { get; set; }
    public int? EstimatedMinutes { get; set; }
    public string? TagsText { get; set; }

    /// <summary>Optional prerequisite task; Guid.Empty / null = none.</summary>
    public Guid? DependsOnTaskId { get; set; }

    // Recurrence (CustomRecurring / Daily)
    public RecurrenceType? RecurrenceType { get; set; }
    public int RecurrenceInterval { get; set; } = 1;
    public string? DaysOfWeek { get; set; }
    public int? DayOfMonth { get; set; }
    public MonthlyRecurrenceMode MonthlyMode { get; set; } = MonthlyRecurrenceMode.DayOfMonth;
    public int? Weekday { get; set; }
    public DateTime? RecurrenceEndDate { get; set; }
    public int? MaxOccurrences { get; set; }

    // Reminder
    public bool ReminderEnabled { get; set; }
    public int ReminderOffsetMinutes { get; set; } = 30;
}
