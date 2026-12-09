using System;

namespace TaskDash.Domain.Entities;

public class TaskInstance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public TaskItem Task { get; set; } = null!;
    public DateTime ScheduledDate { get; set; }
    public CompletionStatus Status { get; set; } = CompletionStatus.Pending;
    public DateTime? CompletedAt { get; set; }
    public string? Notes { get; set; }

    /// <summary>Actual time spent in minutes (optional).</summary>
    public int? ActualMinutes { get; set; }
}

public enum CompletionStatus
{
    Pending,
    Completed,
    Skipped,
    Overdue,
    /// <summary>Completed after the deadline had already passed.</summary>
    CompletedLate
}
