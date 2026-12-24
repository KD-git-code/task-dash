using System;
using System.Collections.Generic;

namespace TaskDash.Domain.Entities;

public class TaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public TaskType Type { get; set; } = TaskType.OneTime;
    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }
    public Priority Priority { get; set; } = Priority.Normal;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? StartDate { get; set; }
    public DateTime? Deadline { get; set; }
    public string? Notes { get; set; }
    public bool IsArchived { get; set; }

    /// <summary>Tracks how many times a task was rescheduled/deferred to a later date for the Task Aging Indicator.</summary>
    public int DeferredCount { get; set; }

    public ICollection<TaskSubtask> Subtasks { get; set; } = new List<TaskSubtask>();

    /// <summary>Planned duration in minutes (optional).</summary>
    public int? EstimatedMinutes { get; set; }

    public RecurrenceRule? Recurrence { get; set; }
    public ICollection<TaskInstance> Instances { get; set; } = new List<TaskInstance>();
    public ICollection<TaskTag> TaskTags { get; set; } = new List<TaskTag>();
    public ICollection<Reminder> Reminders { get; set; } = new List<Reminder>();
    public ICollection<TaskDependency> Dependencies { get; set; } = new List<TaskDependency>();
    public ICollection<TaskDependency> Dependents { get; set; } = new List<TaskDependency>();

    public override string ToString() => Title;
}

public enum TaskType
{
    OneTime,
    Daily,
    CustomRecurring
}

public enum Priority
{
    Low,
    Normal,
    High,
    Critical
}

public enum RecurrenceEditScope
{
    ThisOccurrenceOnly,
    ThisAndFuture,
    EntireSeries
}
