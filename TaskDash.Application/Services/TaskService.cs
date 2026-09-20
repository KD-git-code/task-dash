using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class TaskService : ITaskService
{
    private readonly TaskDashDbContext _db;

    public TaskService(TaskDashDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<TaskItem>> GetAllTasksAsync()
    {
        return await _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .Where(t => !t.IsArchived)
            .ToListAsync();
    }

    public async Task<TaskItem?> GetTaskByIdAsync(Guid id)
    {
        return await _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<TaskItem> CreateTaskAsync(TaskItem task)
    {
        _db.Tasks.Add(task);
        await _db.SaveChangesAsync();
        // Generate instance for today if needed
        if (task.Type == TaskType.OneTime || task.Type == TaskType.Daily)
        {
            await EnsureInstanceForDateAsync(task, DateTime.Today);
        }
        return task;
    }

    public async Task UpdateTaskAsync(TaskItem task)
    {
        _db.Tasks.Update(task);
        await _db.SaveChangesAsync();
    }

    public async Task DeleteTaskAsync(Guid id)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task != null)
        {
            _db.Tasks.Remove(task);
            await _db.SaveChangesAsync();
        }
    }

    public async Task ArchiveTaskAsync(Guid id)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task != null)
        {
            task.IsArchived = true;
            await _db.SaveChangesAsync();
        }
    }

    public async Task<IEnumerable<TaskInstance>> GetInstancesForDateAsync(DateTime date)
    {
        var day = date.Date;
        return await _db.TaskInstances
            .Include(i => i.Task)
            .ThenInclude(t => t.Category)
            .Where(i => i.ScheduledDate.Date == day)
            .ToListAsync();
    }

    public async Task CompleteInstanceAsync(Guid instanceId)
    {
        var instance = await _db.TaskInstances.FindAsync(instanceId);
        if (instance != null)
        {
            instance.Status = CompletionStatus.Completed;
            instance.CompletedAt = DateTime.Now;
            await _db.SaveChangesAsync();
        }
    }

    public async Task UncompleteInstanceAsync(Guid instanceId)
    {
        var instance = await _db.TaskInstances.FindAsync(instanceId);
        if (instance != null)
        {
            instance.Status = CompletionStatus.Pending;
            instance.CompletedAt = null;
            await _db.SaveChangesAsync();
        }
    }

    public async Task GenerateInstancesForDateRangeAsync(DateTime start, DateTime end)
    {
        var tasks = await _db.Tasks
            .Include(t => t.Recurrence)
            .Where(t => !t.IsArchived)
            .ToListAsync();

        for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
        {
            foreach (var task in tasks)
            {
                if (ShouldHaveInstance(task, d))
                {
                    await EnsureInstanceForDateAsync(task, d);
                }
            }
        }
    }

    private bool ShouldHaveInstance(TaskItem task, DateTime date)
    {
        if (task.Type == TaskType.OneTime)
        {
            return task.Deadline?.Date == date || task.StartDate?.Date == date || (task.Deadline == null && task.CreatedAt.Date == date);
        }
        if (task.Type == TaskType.Daily)
        {
            return date >= (task.StartDate?.Date ?? task.CreatedAt.Date);
        }
        if (task.Type == TaskType.CustomRecurring && task.Recurrence != null)
        {
            var rec = task.Recurrence;
            if (rec.Type == RecurrenceType.Daily)
            {
                return date >= (task.StartDate?.Date ?? task.CreatedAt.Date);
            }
            if (rec.Type == RecurrenceType.Weekly && !string.IsNullOrEmpty(rec.DaysOfWeek))
            {
                var days = rec.DaysOfWeek.Split(',').Select(int.Parse).ToHashSet();
                return days.Contains((int)date.DayOfWeek);
            }
        }
        return false;
    }

    private async Task EnsureInstanceForDateAsync(TaskItem task, DateTime date)
    {
        var exists = await _db.TaskInstances.AnyAsync(i => i.TaskId == task.Id && i.ScheduledDate.Date == date.Date);
        if (!exists)
        {
            var instance = new TaskInstance
            {
                TaskId = task.Id,
                ScheduledDate = date.Date,
                Status = date.Date < DateTime.Today ? CompletionStatus.Overdue : CompletionStatus.Pending
            };
            _db.TaskInstances.Add(instance);
            await _db.SaveChangesAsync();
        }
    }
}
