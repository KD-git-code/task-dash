using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public interface ITaskService
{
    Task<IEnumerable<TaskItem>> GetActiveTasksAsync();
    Task<TaskItem?> GetTaskByIdAsync(Guid id);
    Task<TaskItem> CreateTaskAsync(TaskItem task);
    Task UpdateTaskAsync(TaskItem task);
    Task DeleteTaskAsync(Guid id);
    Task ArchiveTaskAsync(Guid id);

    Task<IEnumerable<TaskInstance>> GetInstancesForDateAsync(DateTime date);
    Task<IEnumerable<TaskInstance>> GetOverdueInstancesAsync();
    Task<IEnumerable<TaskInstance>> GetUpcomingInstancesAsync(int daysAhead = 7);

    Task CompleteInstanceAsync(Guid instanceId);
    Task UncompleteInstanceAsync(Guid instanceId);
    Task SkipInstanceAsync(Guid instanceId);

    Task EnsureInstancesAroundTodayAsync(int daysBack = 14, int daysForward = 30);
    Task<IEnumerable<Category>> GetCategoriesAsync();
}
