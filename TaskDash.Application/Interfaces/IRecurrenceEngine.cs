using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public interface IRecurrenceEngine
{
    /// <summary>
    /// Returns true if the given task should have an instance on the specified date.
    /// </summary>
    bool ShouldOccurOn(TaskItem task, DateTime date);

    /// <summary>
    /// Generates (or returns existing) instances for a task across a date range.
    /// Does not mutate historical completed instances.
    /// </summary>
    Task GenerateInstancesAsync(TaskItem task, DateTime start, DateTime end, CancellationToken ct = default);
}
