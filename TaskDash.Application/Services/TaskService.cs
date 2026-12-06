using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class TaskService : ITaskService
{
    private readonly TaskDashDbContext _db;
    private readonly IRecurrenceEngine _recurrence;

    public TaskService(TaskDashDbContext db, IRecurrenceEngine recurrence)
    {
        _db = db;
        _recurrence = recurrence;
    }

    public async Task<IEnumerable<TaskItem>> GetActiveTasksAsync()
    {
        return await _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Where(t => !t.IsArchived)
            .OrderBy(t => t.Title)
            .ToListAsync();
    }

    public async Task<TaskItem?> GetTaskByIdAsync(Guid id)
    {
        return await _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .Include(t => t.Reminders)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<TaskItem> CreateTaskAsync(TaskItem task)
    {
        if (task.Id == Guid.Empty)
            task.Id = Guid.NewGuid();

        task.CreatedAt = DateTime.Now;

        if (task.Type == TaskType.CustomRecurring && task.Recurrence != null)
        {
            task.Recurrence.TaskId = task.Id;
        }

        _db.Tasks.Add(task);
        await _db.SaveChangesAsync();

        // Generate instances: cover past deadline if needed, plus near future
        var genFrom = DateTime.Today.AddDays(-30);
        if (task.Deadline.HasValue && task.Deadline.Value.Date < genFrom)
            genFrom = task.Deadline.Value.Date;
        await _recurrence.GenerateInstancesAsync(task, genFrom, DateTime.Today.AddDays(30));

        return task;
    }

    public async Task UpdateTaskAsync(TaskItem task)
    {
        var existing = await _db.Tasks
            .Include(t => t.Reminders)
            .Include(t => t.Recurrence)
            .FirstOrDefaultAsync(t => t.Id == task.Id);
        if (existing == null) return;

        existing.Title = task.Title;
        existing.Description = task.Description;
        existing.Type = task.Type;
        existing.CategoryId = task.CategoryId;
        existing.Priority = task.Priority;
        existing.StartDate = task.StartDate;
        existing.Deadline = task.Deadline;
        existing.Notes = task.Notes;
        existing.IsArchived = task.IsArchived;

        // Replace reminders
        if (existing.Reminders.Count > 0)
            _db.Reminders.RemoveRange(existing.Reminders);
        if (task.Reminders != null)
        {
            foreach (var r in task.Reminders)
            {
                r.TaskId = existing.Id;
                existing.Reminders.Add(r);
            }
        }

        // Recurrence
        if (task.Type == TaskType.CustomRecurring && task.Recurrence != null)
        {
            if (existing.Recurrence == null)
            {
                task.Recurrence.TaskId = existing.Id;
                existing.Recurrence = task.Recurrence;
            }
            else
            {
                existing.Recurrence.Type = task.Recurrence.Type;
                existing.Recurrence.Interval = task.Recurrence.Interval;
                existing.Recurrence.DaysOfWeek = task.Recurrence.DaysOfWeek;
                existing.Recurrence.DayOfMonth = task.Recurrence.DayOfMonth;
                existing.Recurrence.EndDate = task.Recurrence.EndDate;
            }
        }
        else if (existing.Recurrence != null && task.Type != TaskType.CustomRecurring)
        {
            _db.RecurrenceRules.Remove(existing.Recurrence);
            existing.Recurrence = null;
        }

        await _db.SaveChangesAsync();
    }

    public async Task DeleteTaskAsync(Guid id)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return;

        // Soft-delete preference: archive instead of hard delete to preserve history
        // For explicit delete we still remove (user choice)
        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync();
    }

    public async Task ArchiveTaskAsync(Guid id)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return;
        task.IsArchived = true;
        await _db.SaveChangesAsync();
    }

    public async Task<IEnumerable<TaskInstance>> GetInstancesForDateAsync(DateTime date)
    {
        var day = date.Date;
        return await _db.TaskInstances
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Where(i => i.ScheduledDate.Date == day && !i.Task.IsArchived)
            .OrderBy(i => i.Task.Priority)
            .ThenBy(i => i.Task.Title)
            .ToListAsync();
    }

    public async Task<IEnumerable<TaskInstance>> GetOverdueInstancesAsync()
    {
        var today = DateTime.Today;
        return await _db.TaskInstances
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Where(i => i.ScheduledDate.Date < today
                        && i.Status != CompletionStatus.Completed
                        && i.Status != CompletionStatus.Skipped
                        && !i.Task.IsArchived)
            .OrderBy(i => i.ScheduledDate)
            .ToListAsync();
    }

    public async Task<IEnumerable<TaskInstance>> GetUpcomingInstancesAsync(int daysAhead = 7)
    {
        var today = DateTime.Today;
        var end = today.AddDays(daysAhead);
        return await _db.TaskInstances
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Where(i => i.ScheduledDate.Date > today
                        && i.ScheduledDate.Date <= end
                        && i.Status == CompletionStatus.Pending
                        && !i.Task.IsArchived)
            .OrderBy(i => i.ScheduledDate)
            .ThenBy(i => i.Task.Title)
            .ToListAsync();
    }

    public async Task CompleteInstanceAsync(Guid instanceId)
    {
        var instance = await _db.TaskInstances.FindAsync(instanceId);
        if (instance == null) return;
        instance.Status = CompletionStatus.Completed;
        instance.CompletedAt = DateTime.Now;
        await _db.SaveChangesAsync();
    }

    public async Task UncompleteInstanceAsync(Guid instanceId)
    {
        var instance = await _db.TaskInstances.FindAsync(instanceId);
        if (instance == null) return;
        instance.Status = instance.ScheduledDate.Date < DateTime.Today
            ? CompletionStatus.Overdue
            : CompletionStatus.Pending;
        instance.CompletedAt = null;
        await _db.SaveChangesAsync();
    }

    public async Task SkipInstanceAsync(Guid instanceId)
    {
        var instance = await _db.TaskInstances.FindAsync(instanceId);
        if (instance == null) return;
        instance.Status = CompletionStatus.Skipped;
        instance.CompletedAt = null;
        await _db.SaveChangesAsync();
    }

    public async Task EnsureInstancesAroundTodayAsync(int daysBack = 14, int daysForward = 30)
    {
        var tasks = await _db.Tasks
            .Include(t => t.Recurrence)
            .Where(t => !t.IsArchived)
            .ToListAsync();

        var from = DateTime.Today.AddDays(-daysBack);
        var to = DateTime.Today.AddDays(daysForward);

        foreach (var task in tasks)
        {
            await _recurrence.GenerateInstancesAsync(task, from, to);
        }

        // Mark past pending as overdue
        var overdue = await _db.TaskInstances
            .Where(i => i.ScheduledDate.Date < DateTime.Today && i.Status == CompletionStatus.Pending)
            .ToListAsync();

        foreach (var i in overdue)
            i.Status = CompletionStatus.Overdue;

        if (overdue.Count > 0)
            await _db.SaveChangesAsync();
    }

    public async Task<IEnumerable<Category>> GetCategoriesAsync()
    {
        return await _db.Categories
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<IEnumerable<TaskItem>> GetArchivedTasksAsync()
    {
        return await _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Where(t => t.IsArchived)
            .OrderBy(t => t.Title)
            .ToListAsync();
    }

    public async Task RestoreTaskAsync(Guid id)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return;
        task.IsArchived = false;
        await _db.SaveChangesAsync();
        await _recurrence.GenerateInstancesAsync(task, DateTime.Today.AddDays(-7), DateTime.Today.AddDays(30));
    }

    public async Task<IEnumerable<TaskItem>> SearchTasksAsync(string query, bool includeArchived = false)
    {
        if (string.IsNullOrWhiteSpace(query))
            return includeArchived ? await GetActiveTasksAsync() : await GetActiveTasksAsync();

        var q = query.Trim().ToLowerInvariant();

        var tasks = _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .AsQueryable();

        if (!includeArchived)
            tasks = tasks.Where(t => !t.IsArchived);

        return await tasks
            .Include(t => t.TaskTags)
                .ThenInclude(tt => tt.Tag)
            .Where(t =>
                t.Title.ToLower().Contains(q) ||
                (t.Description != null && t.Description.ToLower().Contains(q)) ||
                (t.Notes != null && t.Notes.ToLower().Contains(q)) ||
                (t.Category != null && t.Category.Name.ToLower().Contains(q)) ||
                t.TaskTags.Any(tt => tt.Tag.Name.ToLower().Contains(q)))
            .OrderBy(t => t.Title)
            .ToListAsync();
    }

    public async Task SetTaskTagsAsync(Guid taskId, string? tagsText)
    {
        var task = await _db.Tasks.FindAsync(taskId);
        if (task == null) return;
        await TagHelper.SetTagsAsync(_db, task, tagsText);
    }

    public async Task<string> GetTaskTagsTextAsync(Guid taskId)
    {
        return await TagHelper.GetTagsTextAsync(_db, taskId);
    }
}
