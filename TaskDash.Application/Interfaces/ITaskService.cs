using TaskDash.Application.Common;
using TaskDash.Application.Models;
using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public interface ITaskService
{
    Task<IEnumerable<TaskItem>> GetActiveTasksAsync();
    Task<IEnumerable<TaskItem>> GetArchivedTasksAsync();
    Task<TaskItem?> GetTaskByIdAsync(Guid id);
    Task<TaskItem> CreateTaskAsync(TaskItem task);
    Task UpdateTaskAsync(TaskItem task);

    /// <summary>Validated create from write model. Prefer this from UI forms.</summary>
    Task<Result<TaskItem>> CreateFromWriteAsync(TaskWriteRequest request);

    /// <summary>Validated update from write model.</summary>
    Task<Result> UpdateFromWriteAsync(TaskWriteRequest request);
    Task DeleteTaskAsync(Guid id);
    Task ArchiveTaskAsync(Guid id);
    Task RestoreTaskAsync(Guid id);
    Task<int> PurgeArchivedTasksAsync();
    Task WipeAllTaskDataAsync();

    Task<IEnumerable<TaskInstance>> GetInstancesForDateAsync(DateTime date);
    Task<IEnumerable<TaskInstance>> GetOverdueInstancesAsync();
    Task<IEnumerable<TaskInstance>> GetUpcomingInstancesAsync(int daysAhead = 7);

    Task CompleteInstanceAsync(Guid instanceId);
    Task UncompleteInstanceAsync(Guid instanceId);
    Task ReopenTaskAsDueTodayAsync(Guid taskId);
    Task CloseTaskAsync(Guid taskId);
    Task SkipInstanceAsync(Guid instanceId);
    Task SetActualMinutesAsync(Guid instanceId, int? minutes);
    Task RefreshOverdueStatusesAsync();

    Task EnsureInstancesAroundTodayAsync(int daysBack = 14, int daysForward = 30);
    Task EnsureInstancesForMonthAsync(int year, int month, bool expandRecurring = false);
    Task<IEnumerable<Category>> GetCategoriesAsync();

    Task<IEnumerable<TaskItem>> SearchTasksAsync(string query, bool includeArchived = false);
    Task SetTaskTagsAsync(Guid taskId, string? tagsText);
    Task<string> GetTaskTagsTextAsync(Guid taskId);

    // ---- Series edit / delete (recurring) ----

    /// <summary>
    /// Update a recurring task with the given scope.
    /// For ThisOccurrenceOnly the selected instance is detached into a one-time task.
    /// For ThisAndFuture a new series starts from the instance date; past instances stay on the old definition.
    /// For EntireSeries the definition is updated and future instances are regenerated.
    /// </summary>
    Task UpdateRecurringTaskAsync(Guid taskId, Guid? instanceId, TaskItem updatedDefinition, RecurrenceEditScope scope);

    /// <summary>
    /// Delete according to scope.
    /// ThisOccurrenceOnly → delete/skip only that instance.
    /// ThisAndFuture → end the series at the instance date (delete future instances).
    /// EntireSeries → archive or delete the whole task definition + instances (historical data preserved if archive).
    /// </summary>
    Task DeleteRecurringAsync(Guid taskId, Guid? instanceId, RecurrenceEditScope scope, bool hardDelete = false);

    // ---- Dependencies ----

    Task AddDependencyAsync(Guid dependentTaskId, Guid prerequisiteTaskId);
    Task RemoveDependencyAsync(Guid dependentTaskId, Guid prerequisiteTaskId);
    Task<IReadOnlyList<TaskItem>> GetPrerequisitesAsync(Guid taskId);
    Task<IReadOnlyList<TaskSubtask>> GetSubtasksAsync(Guid taskId);
    Task<TaskSubtask> AddSubtaskAsync(Guid taskId, string title);
    Task<bool> ToggleSubtaskAsync(Guid subtaskId);
    Task DeleteSubtaskAsync(Guid subtaskId);
    Task<IReadOnlyList<TaskItem>> GetDependentsAsync(Guid taskId);
    Task<bool> IsBlockedAsync(Guid taskId);

    // ---- Advanced filtering ----

    Task<IEnumerable<TaskItem>> FilterTasksAsync(TaskFilter filter);

    Task RescheduleTaskAsync(Guid taskId, Guid? instanceId, DateTime newDate);
    Task UpdateTaskNotesAsync(Guid taskId, string? notes);
}

/// <summary>
/// Combinable filter criteria for the Tasks view.
/// </summary>
public class TaskFilter
{
    public string? SearchText { get; set; }
    public Guid? CategoryId { get; set; }
    public Priority? Priority { get; set; }
    public TaskType? Type { get; set; }
    public CompletionStatus? InstanceStatus { get; set; } // applied against today's instance if present
    public string? Tag { get; set; }
    public bool? IsArchived { get; set; }
    public bool? IsRecurring { get; set; }
    public bool? IsOverdue { get; set; }
    public DateTime? DeadlineFrom { get; set; }
    public DateTime? DeadlineTo { get; set; }
}
