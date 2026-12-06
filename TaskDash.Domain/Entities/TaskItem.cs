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
    public RecurrenceRule? Recurrence { get; set; }
    public ICollection<TaskInstance> Instances { get; set; } = new List<TaskInstance>();
    public ICollection<TaskTag> TaskTags { get; set; } = new List<TaskTag>();
    public ICollection<Reminder> Reminders { get; set; } = new List<Reminder>();

    /// <summary>Tasks that this task depends on (must be completed first).</summary>
    public ICollection<TaskDependency> Dependencies { get; set; } = new List<TaskDependency>();

    /// <summary>Tasks that depend on this task.</summary>
    public ICollection<TaskDependency> Dependents { get; set; } = new List<TaskDependency>();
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

/// <summary>
/// Scope used when editing or deleting a recurring task / instance.
/// </summary>
public enum RecurrenceEditScope
{
    /// <summary>Affect only the selected instance (detach it from the series if needed).</summary>
    ThisOccurrenceOnly,

    /// <summary>Affect this instance and all future instances; leave past history intact.</summary>
    ThisAndFuture,

    /// <summary>Affect the entire recurring series (definition + all instances).</summary>
    EntireSeries
}
