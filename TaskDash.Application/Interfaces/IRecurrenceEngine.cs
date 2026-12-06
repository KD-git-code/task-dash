using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public interface IRecurrenceEngine
{
    /// <summary>
    /// Returns true if the given task should have an instance on the specified date.
    /// </summary>
    bool ShouldOccurOn(TaskItem task, DateTime date);

    /// <summary>
    /// Generates missing instances for a task across a date range.
    /// Does not mutate historical completed instances.
    /// </summary>
    Task GenerateInstancesAsync(TaskItem task, DateTime start, DateTime end, CancellationToken ct = default);

    /// <summary>
    /// Returns the next occurrence on or after <paramref name="from"/>, or null if none within the search window.
    /// </summary>
    DateTime? GetNextOccurrence(TaskItem task, DateTime from, int maxDaysToSearch = 366);
}
