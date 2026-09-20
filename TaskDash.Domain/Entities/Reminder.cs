using System;

namespace TaskDash.Domain.Entities;

public class Reminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public TaskItem Task { get; set; } = null!;
    public TimeSpan OffsetBeforeDeadline { get; set; }
    public bool IsEnabled { get; set; } = true;
}
