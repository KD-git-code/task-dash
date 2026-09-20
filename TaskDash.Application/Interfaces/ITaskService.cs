using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public interface ITaskService
{
    Task<IEnumerable<TaskItem>> GetAllTasksAsync();
    Task<TaskItem?> GetTaskByIdAsync(Guid id);
    Task<TaskItem> CreateTaskAsync(TaskItem task);
    Task UpdateTaskAsync(TaskItem task);
    Task DeleteTaskAsync(Guid id);
    Task ArchiveTaskAsync(Guid id);
    Task<IEnumerable<TaskInstance>> GetInstancesForDateAsync(DateTime date);
    Task CompleteInstanceAsync(Guid instanceId);
    Task UncompleteInstanceAsync(Guid instanceId);
    Task GenerateInstancesForDateRangeAsync(DateTime start, DateTime end);
}
