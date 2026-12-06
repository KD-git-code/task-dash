using System;

namespace TaskDash.Domain.Entities;

/// <summary>
/// Represents that <see cref="DependentTask"/> cannot be considered ready
/// until <see cref="PrerequisiteTask"/> is completed.
/// </summary>
public class TaskDependency
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid DependentTaskId { get; set; }
    public TaskItem DependentTask { get; set; } = null!;

    public Guid PrerequisiteTaskId { get; set; }
    public TaskItem PrerequisiteTask { get; set; } = null!;
}
