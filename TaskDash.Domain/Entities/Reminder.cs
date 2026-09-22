using System;

namespace TaskDash.Domain.Entities;

public class Reminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public TaskItem Task { get; set; } = null!;

    /// <summary>How long before the deadline/due moment to notify.</summary>
    public TimeSpan OffsetBeforeDeadline { get; set; }

    public bool IsEnabled { get; set; } = true;

    /// <summary>Last time a toast was shown for this reminder.</summary>
    public DateTime? LastTriggeredAt { get; set; }

    /// <summary>If set, do not fire again until this time.</summary>
    public DateTime? SnoozeUntil { get; set; }
}
