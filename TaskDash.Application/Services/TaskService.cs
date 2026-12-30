using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Common;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Models;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class TaskService : ITaskService
{
    private readonly IDbContextFactory<TaskDashDbContext> _dbFactory;
    private readonly IRecurrenceEngine _recurrence;

    public TaskService(IDbContextFactory<TaskDashDbContext> dbFactory, IRecurrenceEngine recurrence)
    {
        _dbFactory = dbFactory;
        _recurrence = recurrence;
    }

    private TaskDashDbContext CreateDb() => _dbFactory.CreateDbContext();

    public async Task<IEnumerable<TaskItem>> GetActiveTasksAsync()
    {
        await using var db = CreateDb();
        return await db.Tasks
            .AsNoTracking()
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.Subtasks)
            .Where(t => !t.IsArchived)
            .OrderBy(t => t.Title)
            .ToListAsync();
    }

    public async Task<TaskItem?> GetTaskByIdAsync(Guid id)
    {
        await using var db = CreateDb();
        return await db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .Include(t => t.Reminders)
            .Include(t => t.Subtasks)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<TaskItem> CreateTaskAsync(TaskItem task)
    {
        await using var db = CreateDb();
        if (task.Id == Guid.Empty)
            task.Id = Guid.NewGuid();

        task.CreatedAt = DateTime.Now;
        // Recurring/daily series must not materialise before the user created them
        if (task.Type is TaskType.Daily or TaskType.CustomRecurring)
        {
            if (!task.StartDate.HasValue)
                task.StartDate = DateTime.Today;
            else
                task.StartDate = task.StartDate.Value.Date;
        }

        if (task.Type == TaskType.CustomRecurring && task.Recurrence != null)
        {
            task.Recurrence.TaskId = task.Id;
        }

        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        // Horizon: one-time may need past deadline; recurring only from series start through near future
        DateTime genFrom;
        DateTime genTo = DateTime.Today.AddDays(30);
        if (task.Type is TaskType.Daily or TaskType.CustomRecurring)
        {
            genFrom = task.StartDate?.Date ?? task.CreatedAt.Date;
            // Prefer current week for initial materialisation (calendar expands as needed)
            var weekStart = StartOfWeekMonday(DateTime.Today);
            if (genFrom < weekStart) genFrom = weekStart;
        }
        else
        {
            genFrom = DateTime.Today.AddDays(-30);
            if (task.Deadline.HasValue && task.Deadline.Value.Date < genFrom)
                genFrom = task.Deadline.Value.Date;
        }
        await _recurrence.GenerateInstancesAsync(task, genFrom, genTo);

        return task;
    }

    private static DateTime StartOfWeekMonday(DateTime day)
    {
        var d = day.Date;
        int diff = ((int)d.DayOfWeek + 6) % 7;
        return d.AddDays(-diff);
    }

    public async Task<Result<TaskItem>> CreateFromWriteAsync(TaskWriteRequest request)
    {
        var validation = TaskWriteValidator.Validate(request);
        if (!validation.Succeeded)
            return Result<TaskItem>.Fail(validation.Errors);

        try
        {
            var task = new TaskItem { Id = Guid.NewGuid() };
            TaskWriteValidator.ApplyToEntity(request, task);
            var created = await CreateTaskAsync(task);
            if (!string.IsNullOrWhiteSpace(request.TagsText))
                await SetTaskTagsAsync(created.Id, request.TagsText);
            if (request.DependsOnTaskId is Guid dep && dep != Guid.Empty)
                await AddDependencyAsync(created.Id, dep);
            return Result<TaskItem>.Ok(created);
        }
        catch (Exception ex)
        {
            return Result<TaskItem>.Fail(ex.Message);
        }
    }

    public async Task<Result> UpdateFromWriteAsync(TaskWriteRequest request)
    {
        if (request.Id is null || request.Id == Guid.Empty)
            return Result.Fail("Task id is required for update.");
        var validation = TaskWriteValidator.Validate(request);
        if (!validation.Succeeded)
            return Result.Fail(validation.Errors);

        var existing = await GetTaskByIdAsync(request.Id.Value);
        if (existing is null)
            return Result.Fail("Task not found.");

        try
        {
            TaskWriteValidator.ApplyToEntity(request, existing);
            await UpdateTaskAsync(existing);
            await SetTaskTagsAsync(existing.Id, request.TagsText);

            var prereqs = await GetPrerequisitesAsync(existing.Id);
            foreach (var p in prereqs)
                await RemoveDependencyAsync(existing.Id, p.Id);
            if (request.DependsOnTaskId is Guid dep && dep != Guid.Empty)
                await AddDependencyAsync(existing.Id, dep);

            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public async Task UpdateTaskAsync(TaskItem task)
    {
        await using var db = CreateDb();
        var existing = await db.Tasks
            .Include(t => t.Reminders)
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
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
        existing.EstimatedMinutes = task.EstimatedMinutes;

        // Replace reminders
        if (existing.Reminders.Count > 0)
            db.Reminders.RemoveRange(existing.Reminders);
        if (task.Reminders != null)
        {
            foreach (var r in task.Reminders)
            {
                r.TaskId = existing.Id;
                existing.Reminders.Add(r);
            }
        }

        // Recurrence definition
        if (task.Type == TaskType.CustomRecurring && task.Recurrence != null)
        {
            if (existing.Recurrence == null)
            {
                existing.Recurrence = new RecurrenceRule { TaskId = existing.Id };
            }
            existing.Recurrence.Type = task.Recurrence.Type;
            existing.Recurrence.Interval = task.Recurrence.Interval;
            existing.Recurrence.DaysOfWeek = task.Recurrence.DaysOfWeek;
            existing.Recurrence.DayOfMonth = task.Recurrence.DayOfMonth;
            existing.Recurrence.MonthlyMode = task.Recurrence.MonthlyMode;
            existing.Recurrence.Weekday = task.Recurrence.Weekday;
            existing.Recurrence.EndDate = task.Recurrence.EndDate;
            existing.Recurrence.MaxOccurrences = task.Recurrence.MaxOccurrences;
        }
        else if (existing.Recurrence != null)
        {
            db.RecurrenceRules.Remove(existing.Recurrence);
            existing.Recurrence = null;
        }

        await db.SaveChangesAsync();

        // Keep instances in sync with the new definition (calendar / today / analytics)
        await SyncInstancesWithDefinitionAsync(db, existing);
    }

    /// <summary>
    /// Removes future instances that no longer match the rule, then regenerates
    /// the near-term window. Historical completed/skipped instances are kept.
    /// </summary>
    private async Task SyncInstancesWithDefinitionAsync(TaskDashDbContext db, TaskItem task)
    {
        // Reload with instances + recurrence for accurate ShouldOccurOn checks
        var tracked = await db.Tasks
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .FirstOrDefaultAsync(t => t.Id == task.Id);
        if (tracked == null) return;

        var today = DateTime.Today;
        var horizon = today.AddDays(60);

        // Drop future (and today pending) instances that no longer belong
        var toRemove = tracked.Instances
            .Where(i =>
            {
                var d = i.ScheduledDate.Date;
                // Never destroy historical completion records before today
                if (d < today && i.Status is CompletionStatus.Completed or CompletionStatus.Skipped)
                    return false;
                // Remove anything from today onward that the rule no longer schedules
                if (d >= today && !_recurrence.ShouldOccurOn(tracked, d))
                    return true;
                // One-time: also remove other future dates if deadline moved
                if (tracked.Type == TaskType.OneTime && d >= today && !_recurrence.ShouldOccurOn(tracked, d))
                    return true;
                return false;
            })
            .ToList();

        if (toRemove.Count > 0)
            db.TaskInstances.RemoveRange(toRemove);

        await db.SaveChangesAsync();

        DateTime genFrom;
        DateTime genTo = horizon;
        if (tracked.Type is TaskType.Daily or TaskType.CustomRecurring)
        {
            var seriesStart = tracked.StartDate?.Date ?? tracked.CreatedAt.Date;
            var weekStart = StartOfWeekMonday(today);
            genFrom = seriesStart > weekStart ? seriesStart : weekStart;
        }
        else
        {
            genFrom = today.AddDays(-7);
        }
        await _recurrence.GenerateInstancesAsync(tracked, genFrom, genTo);
    }

    public async Task DeleteTaskAsync(Guid id)
    {
        await using var db = CreateDb();
        var task = await db.Tasks.FindAsync(id);
        if (task == null) return;

        // Soft-delete preference: archive instead of hard delete to preserve history
        // For explicit delete we still remove (user choice)
        db.Tasks.Remove(task);
        await db.SaveChangesAsync();
    }

    public async Task ArchiveTaskAsync(Guid id)
    {
        await using var db = CreateDb();
        var task = await db.Tasks.FindAsync(id);
        if (task == null) return;
        task.IsArchived = true;
        await db.SaveChangesAsync();
    }

    public async Task<IEnumerable<TaskInstance>> GetInstancesForDateAsync(DateTime date)
    {
        await using var db = CreateDb();
        var day = date.Date;
        return await db.TaskInstances
            .AsNoTracking()
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Include(i => i.Task)
                .ThenInclude(t => t!.Subtasks)
            .Where(i => i.ScheduledDate.Date == day && !i.Task.IsArchived)
            .OrderBy(i => i.Task.Priority)
            .ThenBy(i => i.Task.Title)
            .ToListAsync();
    }

    public async Task<IEnumerable<TaskInstance>> GetOverdueInstancesAsync()
    {
        await using var db = CreateDb();
        var today = DateTime.Today;
        var weekStart = StartOfWeekMonday(today);

        var items = await db.TaskInstances
            .AsNoTracking()
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Include(i => i.Task)
                .ThenInclude(t => t!.Subtasks)
            .Where(i => i.Task != null
                        && i.ScheduledDate.Date < today
                        && i.Status != CompletionStatus.Completed
                        && i.Status != CompletionStatus.CompletedLate
                        && i.Status != CompletionStatus.Skipped
                        && !i.Task!.IsArchived)
            .OrderBy(i => i.ScheduledDate)
            .ToListAsync();

        // One-time: all past incomplete. Daily/recurring: only within the current week
        // and never before the series start (creation / StartDate).
        return items.Where(i =>
        {
            var task = i.Task!;
            var seriesStart = task.StartDate?.Date ?? task.CreatedAt.Date;
            if (i.ScheduledDate.Date < seriesStart)
                return false;

            if (task.Type is TaskType.Daily or TaskType.CustomRecurring)
                return i.ScheduledDate.Date >= weekStart;

            return true; // one-time
        });
    }

    public async Task<IEnumerable<TaskInstance>> GetUpcomingInstancesAsync(int daysAhead = 7)
    {
        await using var db = CreateDb();
        var today = DateTime.Today;
        var end = today.AddDays(daysAhead);
        return await db.TaskInstances
            .AsNoTracking()
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Include(i => i.Task)
                .ThenInclude(t => t!.Subtasks)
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
        await using var db = CreateDb();
        var instance = await db.TaskInstances
            .Include(i => i.Task)
            .FirstOrDefaultAsync(i => i.Id == instanceId);
        if (instance == null) return;

        var now = DateTime.Now;
        instance.CompletedAt = now;

        // Completed late if scheduled day is in the past, or deadline time has passed on a one-time task
        var late = instance.ScheduledDate.Date < now.Date;
        if (!late && instance.Task?.Deadline is DateTime dl && dl.Date == instance.ScheduledDate.Date && now > dl)
            late = true;

        instance.Status = late ? CompletionStatus.CompletedLate : CompletionStatus.Completed;
        await db.SaveChangesAsync();
    }

    public async Task UncompleteInstanceAsync(Guid instanceId)
    {
        await using var db = CreateDb();
        var instance = await db.TaskInstances.FindAsync(instanceId);
        if (instance == null) return;
        instance.Status = ResolveOpenStatus(instance.ScheduledDate, instance.TaskId);
        instance.CompletedAt = null;
        await db.SaveChangesAsync();
    }

    public async Task ReopenTaskAsDueTodayAsync(Guid taskId)
    {
        await using var db = CreateDb();
        var task = await db.Tasks
            .Include(t => t.Recurrence)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return;

        var today = DateTime.Today;
        task.Deadline = today.AddHours(23).AddMinutes(59);
        if (task.Type == TaskType.OneTime)
            task.StartDate = today;

        await db.SaveChangesAsync();
        await _recurrence.GenerateInstancesAsync(task, today, today);

        var inst = await db.TaskInstances
            .FirstOrDefaultAsync(i => i.TaskId == taskId && i.ScheduledDate.Date == today);
        if (inst != null)
        {
            inst.Status = CompletionStatus.Pending;
            inst.CompletedAt = null;
        }
        else
        {
            db.TaskInstances.Add(new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = taskId,
                ScheduledDate = today,
                Status = CompletionStatus.Pending
            });
        }
        await db.SaveChangesAsync();
        await RefreshOverdueStatusesAsync();
    }

    public async Task CloseTaskAsync(Guid taskId)
    {
        await using var db = CreateDb();
        var today = DateTime.Today;

        // Prefer open instances (overdue / today / future open)
        var open = await db.TaskInstances
            .Where(i => i.TaskId == taskId
                        && i.Status != CompletionStatus.Completed
                        && i.Status != CompletionStatus.CompletedLate
                        && i.Status != CompletionStatus.Skipped)
            .OrderByDescending(i => i.ScheduledDate)
            .ToListAsync();

        var inst = open.FirstOrDefault(i => i.ScheduledDate.Date == today)
                   ?? open.FirstOrDefault(i => i.ScheduledDate.Date < today)
                   ?? open.FirstOrDefault();

        if (inst != null)
        {
            await CompleteInstanceAsync(inst.Id);
            return;
        }

        // No open instance: if today is already completed, no-op (avoids UNIQUE crash)
        var todayInst = await db.TaskInstances
            .FirstOrDefaultAsync(i => i.TaskId == taskId && i.ScheduledDate.Date == today);
        if (todayInst != null)
        {
            if (todayInst.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate)
                return; // already closed
            await CompleteInstanceAsync(todayInst.Id);
            return;
        }

        // Truly no instance for today — create and complete once
        inst = new TaskInstance
        {
            Id = Guid.NewGuid(),
            TaskId = taskId,
            ScheduledDate = today,
            Status = CompletionStatus.Pending
        };
        db.TaskInstances.Add(inst);
        await db.SaveChangesAsync();
        await CompleteInstanceAsync(inst.Id);
    }

    public async Task SkipInstanceAsync(Guid instanceId)
    {
        await using var db = CreateDb();
        var instance = await db.TaskInstances.FindAsync(instanceId);
        if (instance == null) return;
        instance.Status = CompletionStatus.Skipped;
        instance.CompletedAt = null;
        await db.SaveChangesAsync();
    }

    public async Task SetActualMinutesAsync(Guid instanceId, int? minutes)
    {
        await using var db = CreateDb();
        var instance = await db.TaskInstances.FindAsync(instanceId);
        if (instance == null) return;
        instance.ActualMinutes = minutes is < 0 ? null : minutes;
        await db.SaveChangesAsync();
    }

    public async Task EnsureInstancesAroundTodayAsync(int daysBack = 14, int daysForward = 30)
    {
        await using var db = CreateDb();
        var tasks = await db.Tasks
            .AsNoTracking()
            .Include(t => t.Recurrence)
            .Where(t => !t.IsArchived)
            .ToListAsync();

        if (tasks.Count == 0)
            return;

        var today = DateTime.Today;
        var weekStart = StartOfWeekMonday(today);
        var weekEnd = weekStart.AddDays(6);

        var minFrom = today.AddDays(-daysBack);
        var maxTo = today.AddDays(Math.Max(daysForward, 7));
        if (weekStart < minFrom) minFrom = weekStart;
        var forwardEnd = weekEnd.AddDays(Math.Max(0, daysForward - 7));
        if (forwardEnd > maxTo) maxTo = forwardEnd;

        var taskIds = tasks.Select(t => t.Id).ToList();
        var existingPairs = await db.TaskInstances
            .AsNoTracking()
            .Where(i => taskIds.Contains(i.TaskId) && i.ScheduledDate >= minFrom && i.ScheduledDate <= maxTo)
            .Select(i => new { i.TaskId, Day = i.ScheduledDate.Date })
            .ToListAsync();

        var existingSet = existingPairs
            .Select(x => (x.TaskId, x.Day))
            .ToHashSet();

        var added = 0;
        foreach (var task in tasks)
        {
            DateTime from;
            DateTime to;
            if (task.Type is TaskType.Daily or TaskType.CustomRecurring)
            {
                var seriesStart = task.StartDate?.Date ?? task.CreatedAt.Date;
                from = seriesStart > weekStart ? seriesStart : weekStart;
                to = weekEnd.AddDays(Math.Max(0, daysForward - 7));
                if (to < from) to = from;
            }
            else
            {
                from = today.AddDays(-daysBack);
                to = today.AddDays(daysForward);
            }

            for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
            {
                if (!_recurrence.ShouldOccurOn(task, d)) continue;
                if (!existingSet.Add((task.Id, d))) continue;

                db.TaskInstances.Add(new TaskInstance
                {
                    TaskId = task.Id,
                    ScheduledDate = d,
                    Status = d < today ? CompletionStatus.Overdue : CompletionStatus.Pending
                });
                added++;
            }
        }

        if (added > 0)
            await db.SaveChangesAsync();

        // Optional M6 policy: carry incomplete daily tasks into today by marking
        // earlier-in-week open Daily instances as Skipped (keeps Today calm, analytics honest).
        try
        {
            var carryDaily = await db.AppSettings
                .AsNoTracking()
                .Where(s => s.Id == AppSettings.DefaultId)
                .Select(s => s.CarryIncompleteDailyToToday)
                .FirstOrDefaultAsync();

            if (carryDaily)
            {
                var pastOpenDaily = await db.TaskInstances
                    .Include(i => i.Task)
                    .Where(i => i.Task.Type == TaskType.Daily
                                && !i.Task.IsArchived
                                && i.ScheduledDate.Date < today
                                && i.ScheduledDate.Date >= weekStart
                                && (i.Status == CompletionStatus.Pending || i.Status == CompletionStatus.Overdue))
                    .ToListAsync();

                if (pastOpenDaily.Count > 0)
                {
                    foreach (var inst in pastOpenDaily)
                        inst.Status = CompletionStatus.Skipped;
                    await db.SaveChangesAsync();
                }
            }
        }
        catch { /* ignore if settings table unavailable in minimal test setups */ }

        await RefreshOverdueStatusesAsync();
    }

    /// <summary>
    /// Materialise instances for a calendar month. When <paramref name="expandRecurring"/>
    /// is false, recurring tasks only get that month (clamped to series start).
    /// When true, generate a wide historical/future window for recurring tasks.
    /// </summary>
    public async Task EnsureInstancesForMonthAsync(int year, int month, bool expandRecurring = false)
    {
        await using var db = CreateDb();
        var tasks = await db.Tasks
            .Include(t => t.Recurrence)
            .Where(t => !t.IsArchived)
            .ToListAsync();

        var monthStart = new DateTime(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        foreach (var task in tasks)
        {
            DateTime from;
            DateTime to;
            if (task.Type is TaskType.Daily or TaskType.CustomRecurring)
            {
                var seriesStart = task.StartDate?.Date ?? task.CreatedAt.Date;
                if (expandRecurring)
                {
                    // Cascade across the viewed month and beyond
                    from = seriesStart > monthStart ? seriesStart : monthStart;
                    to = monthEnd;
                }
                else
                {
                    // Active month only: do not materialise recurring into other months
                    var now = DateTime.Today;
                    if (year != now.Year || month != now.Month)
                        continue;
                    from = seriesStart > monthStart ? seriesStart : monthStart;
                    to = monthEnd;
                }
            }
            else
            {
                from = monthStart.AddDays(-7);
                to = monthEnd.AddDays(7);
            }

            if (to >= from)
                await _recurrence.GenerateInstancesAsync(task, from, to);
        }

        await RefreshOverdueStatusesAsync();
    }

    /// <summary>
    /// Pending instances whose scheduled date is before today become Overdue.
    /// Future instances are never overdue. Completed/Skipped/CompletedLate are left alone.
    /// Today stays Pending until end of day (or deadline time for timed one-time tasks).
    /// </summary>
    public async Task RefreshOverdueStatusesAsync()
    {
        await using var db = CreateDb();
        var now = DateTime.Now;
        var today = now.Date;

        var open = await db.TaskInstances
            .Include(i => i.Task)
            .Where(i => i.Status == CompletionStatus.Pending || i.Status == CompletionStatus.Overdue)
            .Where(i => !i.Task.IsArchived)
            .ToListAsync();

        var changed = false;
        foreach (var i in open)
        {
            var next = ResolveOpenStatus(i.ScheduledDate, i.Task, now);
            if (i.Status != next)
            {
                i.Status = next;
                changed = true;
            }
        }

        if (changed)
            await db.SaveChangesAsync();
    }

    private static CompletionStatus ResolveOpenStatus(DateTime scheduledDate, Guid unusedTaskId)
        => scheduledDate.Date < DateTime.Today ? CompletionStatus.Overdue : CompletionStatus.Pending;

    private static CompletionStatus ResolveOpenStatus(DateTime scheduledDate, TaskItem? task, DateTime now)
    {
        var day = scheduledDate.Date;
        // Future calendar days are never overdue
        if (day > now.Date)
            return CompletionStatus.Pending;

        // Past calendar days are overdue
        if (day < now.Date)
            return CompletionStatus.Overdue;

        // Today: overdue only if there is a concrete deadline time that has passed
        if (task?.Deadline is DateTime dl && dl.Date == day && now > dl)
            return CompletionStatus.Overdue;

        return CompletionStatus.Pending;
    }

    public async Task<IEnumerable<Category>> GetCategoriesAsync()
    {
        await using var db = CreateDb();
        return await db.Categories
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<IEnumerable<TaskItem>> GetArchivedTasksAsync()
    {
        await using var db = CreateDb();
        return await db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Where(t => t.IsArchived)
            .OrderBy(t => t.Title)
            .ToListAsync();
    }

    public async Task RestoreTaskAsync(Guid id)
    {
        await using var db = CreateDb();
        var task = await db.Tasks.FindAsync(id);
        if (task == null) return;
        task.IsArchived = false;
        await db.SaveChangesAsync();
        await _recurrence.GenerateInstancesAsync(task, DateTime.Today.AddDays(-7), DateTime.Today.AddDays(30));
    }

    public async Task<IEnumerable<TaskItem>> SearchTasksAsync(string query, bool includeArchived = false)
    {
        await using var db = CreateDb();
        if (string.IsNullOrWhiteSpace(query))
        {
            var all = db.Tasks
                .AsNoTracking()
                .Include(t => t.Category)
                .Include(t => t.Recurrence)
                .AsQueryable();
            if (!includeArchived)
                all = all.Where(t => !t.IsArchived);
            return await all.OrderBy(t => t.Title).ToListAsync();
        }

        var q = query.Trim().ToLowerInvariant();

        var tasks = db.Tasks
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
        await using var db = CreateDb();
        var task = await db.Tasks.FindAsync(taskId);
        if (task == null) return;
        await TagHelper.SetTagsAsync(db, task, tagsText);
    }

    public async Task<string> GetTaskTagsTextAsync(Guid taskId)
    {
        await using var db = CreateDb();
        return await TagHelper.GetTagsTextAsync(db, taskId);
    }

    // ------------------------------------------------------------------
    // Series edit / delete
    // ------------------------------------------------------------------

    public async Task UpdateRecurringTaskAsync(
        Guid taskId,
        Guid? instanceId,
        TaskItem updatedDefinition,
        RecurrenceEditScope scope)
    {
        await using var db = CreateDb();
        var task = await db.Tasks
            .Include(t => t.Recurrence)
            .Include(t => t.Reminders)
            .Include(t => t.Instances)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return;

        switch (scope)
        {
            case RecurrenceEditScope.ThisOccurrenceOnly:
            {
                if (!instanceId.HasValue) return;
                var instance = task.Instances.FirstOrDefault(i => i.Id == instanceId.Value);
                if (instance == null) return;

                // Detach: create a one-time task for this date only, remove the instance from the series
                var oneTime = new TaskItem
                {
                    Id = Guid.NewGuid(),
                    Title = updatedDefinition.Title,
                    Description = updatedDefinition.Description,
                    Type = TaskType.OneTime,
                    CategoryId = updatedDefinition.CategoryId,
                    Priority = updatedDefinition.Priority,
                    CreatedAt = DateTime.Now,
                    StartDate = instance.ScheduledDate,
                    Deadline = updatedDefinition.Deadline ?? instance.ScheduledDate,
                    Notes = updatedDefinition.Notes,
                    IsArchived = false
                };
                db.Tasks.Add(oneTime);

                // Move completion state to the new one-time instance
                db.TaskInstances.Remove(instance);
                db.TaskInstances.Add(new TaskInstance
                {
                    TaskId = oneTime.Id,
                    ScheduledDate = instance.ScheduledDate,
                    Status = instance.Status,
                    CompletedAt = instance.CompletedAt,
                    Notes = instance.Notes
                });
                await db.SaveChangesAsync();
                break;
            }

            case RecurrenceEditScope.ThisAndFuture:
            {
                if (!instanceId.HasValue) return;
                var instance = task.Instances.FirstOrDefault(i => i.Id == instanceId.Value);
                if (instance == null) return;

                var splitDate = instance.ScheduledDate.Date;

                // End the old series just before the split date
                if (task.Recurrence != null)
                    task.Recurrence.EndDate = splitDate.AddDays(-1);

                // Delete future instances of the old series (keep past + the split instance will be recreated)
                var future = task.Instances.Where(i => i.ScheduledDate.Date >= splitDate).ToList();
                db.TaskInstances.RemoveRange(future);

                // Create a new series starting at splitDate with the updated definition
                var newTask = new TaskItem
                {
                    Id = Guid.NewGuid(),
                    Title = updatedDefinition.Title,
                    Description = updatedDefinition.Description,
                    Type = updatedDefinition.Type,
                    CategoryId = updatedDefinition.CategoryId,
                    Priority = updatedDefinition.Priority,
                    CreatedAt = DateTime.Now,
                    StartDate = splitDate,
                    Deadline = updatedDefinition.Deadline,
                    Notes = updatedDefinition.Notes,
                    EstimatedMinutes = updatedDefinition.EstimatedMinutes,
                    IsArchived = false
                };
                if (updatedDefinition.Type == TaskType.CustomRecurring && updatedDefinition.Recurrence != null)
                {
                    newTask.Recurrence = new RecurrenceRule
                    {
                        Type = updatedDefinition.Recurrence.Type,
                        Interval = updatedDefinition.Recurrence.Interval,
                        DaysOfWeek = updatedDefinition.Recurrence.DaysOfWeek,
                        DayOfMonth = updatedDefinition.Recurrence.DayOfMonth,
                        MonthlyMode = updatedDefinition.Recurrence.MonthlyMode,
                        Weekday = updatedDefinition.Recurrence.Weekday,
                        EndDate = updatedDefinition.Recurrence.EndDate,
                        MaxOccurrences = updatedDefinition.Recurrence.MaxOccurrences
                    };
                }
                else if (updatedDefinition.Type == TaskType.Daily)
                {
                    newTask.Type = TaskType.Daily;
                }

                db.Tasks.Add(newTask);
                await db.SaveChangesAsync();
                await _recurrence.GenerateInstancesAsync(newTask, splitDate, DateTime.Today.AddDays(30));
                break;
            }

            case RecurrenceEditScope.EntireSeries:
            default:
            {
                // Update definition in place, then fully re-sync instances with the new rule
                task.Title = updatedDefinition.Title;
                task.Description = updatedDefinition.Description;
                task.Type = updatedDefinition.Type;
                task.CategoryId = updatedDefinition.CategoryId;
                task.Priority = updatedDefinition.Priority;
                task.StartDate = updatedDefinition.StartDate ?? task.StartDate;
                task.Deadline = updatedDefinition.Deadline;
                task.Notes = updatedDefinition.Notes;
                task.EstimatedMinutes = updatedDefinition.EstimatedMinutes;
                // Ensure EF tracks scalar change (some SQLite paths skip unmodified nulls)
                db.Entry(task).Property(x => x.EstimatedMinutes).IsModified = true;
                db.Entry(task).Property(x => x.Title).IsModified = true;

                if (updatedDefinition.Type == TaskType.CustomRecurring && updatedDefinition.Recurrence != null)
                {
                    if (task.Recurrence == null)
                        task.Recurrence = new RecurrenceRule { TaskId = task.Id };
                    task.Recurrence.Type = updatedDefinition.Recurrence.Type;
                    task.Recurrence.Interval = updatedDefinition.Recurrence.Interval;
                    task.Recurrence.DaysOfWeek = updatedDefinition.Recurrence.DaysOfWeek;
                    task.Recurrence.DayOfMonth = updatedDefinition.Recurrence.DayOfMonth;
                    task.Recurrence.MonthlyMode = updatedDefinition.Recurrence.MonthlyMode;
                    task.Recurrence.Weekday = updatedDefinition.Recurrence.Weekday;
                    task.Recurrence.EndDate = updatedDefinition.Recurrence.EndDate;
                    task.Recurrence.MaxOccurrences = updatedDefinition.Recurrence.MaxOccurrences;
                }
                else if (task.Recurrence != null)
                {
                    // Switching to OneTime or Daily — drop the custom rule
                    db.RecurrenceRules.Remove(task.Recurrence);
                    task.Recurrence = null;
                }

                // Replace reminders if provided
                if (updatedDefinition.Reminders != null)
                {
                    if (task.Reminders.Count > 0)
                        db.Reminders.RemoveRange(task.Reminders);
                    foreach (var r in updatedDefinition.Reminders)
                    {
                        r.TaskId = task.Id;
                        task.Reminders.Add(r);
                    }
                }

                await db.SaveChangesAsync();
                await SyncInstancesWithDefinitionAsync(db, task);
                break;
            }
        }
    }

    public async Task DeleteRecurringAsync(
        Guid taskId,
        Guid? instanceId,
        RecurrenceEditScope scope,
        bool hardDelete = false)
    {
        await using var db = CreateDb();
        var task = await db.Tasks
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return;

        switch (scope)
        {
            case RecurrenceEditScope.ThisOccurrenceOnly:
            {
                if (!instanceId.HasValue) return;
                var instance = task.Instances.FirstOrDefault(i => i.Id == instanceId.Value);
                if (instance == null) return;
                db.TaskInstances.Remove(instance);
                await db.SaveChangesAsync();
                break;
            }

            case RecurrenceEditScope.ThisAndFuture:
            {
                if (!instanceId.HasValue) return;
                var instance = task.Instances.FirstOrDefault(i => i.Id == instanceId.Value);
                if (instance == null) return;
                var splitDate = instance.ScheduledDate.Date;

                if (task.Recurrence != null)
                    task.Recurrence.EndDate = splitDate.AddDays(-1);

                var future = task.Instances.Where(i => i.ScheduledDate.Date >= splitDate).ToList();
                db.TaskInstances.RemoveRange(future);
                await db.SaveChangesAsync();
                break;
            }

            case RecurrenceEditScope.EntireSeries:
            default:
            {
                if (hardDelete)
                {
                    // Cascade will remove instances, recurrence, reminders
                    db.Tasks.Remove(task);
                }
                else
                {
                    task.IsArchived = true;
                    if (task.Recurrence != null)
                        task.Recurrence.EndDate = DateTime.Today.AddDays(-1);
                }
                await db.SaveChangesAsync();
                break;
            }
        }
    }

    // ------------------------------------------------------------------
    // Dependencies
    // ------------------------------------------------------------------

    public async Task AddDependencyAsync(Guid dependentTaskId, Guid prerequisiteTaskId)
    {
        await using var db = CreateDb();
        if (dependentTaskId == prerequisiteTaskId)
            throw new InvalidOperationException("A task cannot depend on itself.");

        // Prevent simple cycles: prerequisite must not already depend (directly) on dependent
        var reverseExists = await db.TaskDependencies
            .AnyAsync(d => d.DependentTaskId == prerequisiteTaskId && d.PrerequisiteTaskId == dependentTaskId);
        if (reverseExists)
            throw new InvalidOperationException("Adding this dependency would create a cycle.");

        var exists = await db.TaskDependencies
            .AnyAsync(d => d.DependentTaskId == dependentTaskId && d.PrerequisiteTaskId == prerequisiteTaskId);
        if (exists) return;

        db.TaskDependencies.Add(new TaskDependency
        {
            DependentTaskId = dependentTaskId,
            PrerequisiteTaskId = prerequisiteTaskId
        });
        await db.SaveChangesAsync();
    }

    public async Task RemoveDependencyAsync(Guid dependentTaskId, Guid prerequisiteTaskId)
    {
        await using var db = CreateDb();
        var link = await db.TaskDependencies
            .FirstOrDefaultAsync(d => d.DependentTaskId == dependentTaskId && d.PrerequisiteTaskId == prerequisiteTaskId);
        if (link == null) return;
        db.TaskDependencies.Remove(link);
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<TaskItem>> GetPrerequisitesAsync(Guid taskId)
    {
        await using var db = CreateDb();
        return await db.TaskDependencies
            .Where(d => d.DependentTaskId == taskId)
            .Include(d => d.PrerequisiteTask)
                .ThenInclude(t => t.Category)
            .Select(d => d.PrerequisiteTask)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<TaskSubtask>> GetSubtasksAsync(Guid taskId)
    {
        await using var db = CreateDb();
        return await db.TaskSubtasks
            .AsNoTracking()
            .Where(s => s.TaskItemId == taskId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.CreatedAt)
            .ToListAsync();
    }

    public async Task<TaskSubtask> AddSubtaskAsync(Guid taskId, string title)
    {
        await using var db = CreateDb();
        var maxOrder = await db.TaskSubtasks
            .Where(s => s.TaskItemId == taskId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync() ?? -1;

        var subtask = new TaskSubtask
        {
            Id = Guid.NewGuid(),
            TaskItemId = taskId,
            Title = title.Trim(),
            IsCompleted = false,
            SortOrder = maxOrder + 1,
            CreatedAt = DateTime.UtcNow
        };

        db.TaskSubtasks.Add(subtask);
        await db.SaveChangesAsync();
        return subtask;
    }

    public async Task<bool> ToggleSubtaskAsync(Guid subtaskId)
    {
        await using var db = CreateDb();
        var subtask = await db.TaskSubtasks.FindAsync(subtaskId);
        if (subtask == null) return false;
        subtask.IsCompleted = !subtask.IsCompleted;
        await db.SaveChangesAsync();
        return subtask.IsCompleted;
    }

    public async Task DeleteSubtaskAsync(Guid subtaskId)
    {
        await using var db = CreateDb();
        var subtask = await db.TaskSubtasks.FindAsync(subtaskId);
        if (subtask == null) return;
        db.TaskSubtasks.Remove(subtask);
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<TaskItem>> GetDependentsAsync(Guid taskId)
    {
        await using var db = CreateDb();
        return await db.TaskDependencies
            .Where(d => d.PrerequisiteTaskId == taskId)
            .Include(d => d.DependentTask)
                .ThenInclude(t => t.Category)
            .Where(d => !d.DependentTask.IsArchived)
            .Select(d => d.DependentTask)
            .ToListAsync();
    }

    public async Task<bool> IsBlockedAsync(Guid taskId)
    {
        await using var db = CreateDb();
        // A task is blocked if any prerequisite has no completed instance
        // (for one-time: the single instance; for recurring we consider the series "done" only if latest is completed — simplified: any incomplete prerequisite instance that is overdue or pending counts)
        var prereqIds = await db.TaskDependencies
            .Where(d => d.DependentTaskId == taskId)
            .Select(d => d.PrerequisiteTaskId)
            .ToListAsync();

        if (prereqIds.Count == 0) return false;

        foreach (var pid in prereqIds)
        {
            var hasCompleted = await db.TaskInstances
                .AnyAsync(i => i.TaskId == pid && i.Status == CompletionStatus.Completed);
            if (!hasCompleted)
                return true; // at least one prerequisite never completed
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Advanced filtering
    // ------------------------------------------------------------------

    public async Task<IEnumerable<TaskItem>> FilterTasksAsync(TaskFilter filter)
    {
        await using var db = CreateDb();
        var q = db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.TaskTags)
                .ThenInclude(tt => tt.Tag)
            .Include(t => t.Instances)
            .Include(t => t.Subtasks)
            .AsQueryable();

        if (filter.IsArchived == true)
            q = q.Where(t => t.IsArchived);
        else if (filter.IsArchived == false || filter.IsArchived == null)
            q = q.Where(t => !t.IsArchived);

        if (filter.CategoryId.HasValue && filter.CategoryId.Value != Guid.Empty)
            q = q.Where(t => t.CategoryId == filter.CategoryId);

        if (filter.Priority.HasValue)
            q = q.Where(t => t.Priority == filter.Priority);

        if (filter.Type.HasValue)
            q = q.Where(t => t.Type == filter.Type);

        if (filter.IsRecurring == true)
            q = q.Where(t => t.Type == TaskType.Daily || t.Type == TaskType.CustomRecurring);
        else if (filter.IsRecurring == false)
            q = q.Where(t => t.Type == TaskType.OneTime);

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var tag = filter.Tag.Trim().TrimStart('#').ToLowerInvariant();
            q = q.Where(t => t.TaskTags.Any(tt => tt.Tag.Name.ToLower() == tag));
        }

        if (filter.DeadlineFrom.HasValue)
            q = q.Where(t => t.Deadline != null && t.Deadline >= filter.DeadlineFrom);
        if (filter.DeadlineTo.HasValue)
            q = q.Where(t => t.Deadline != null && t.Deadline <= filter.DeadlineTo);

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var s = filter.SearchText.Trim().ToLowerInvariant();
            q = q.Where(t =>
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s)) ||
                (t.Notes != null && t.Notes.ToLower().Contains(s)) ||
                (t.Category != null && t.Category.Name.ToLower().Contains(s)) ||
                t.TaskTags.Any(tt => tt.Tag.Name.ToLower().Contains(s)));
        }

        if (filter.IsOverdue == true)
        {
            var today = DateTime.Today;
            q = q.Where(t => t.Instances.Any(i =>
                i.ScheduledDate.Date < today &&
                i.Status != CompletionStatus.Completed &&
                i.Status != CompletionStatus.CompletedLate &&
                i.Status != CompletionStatus.Skipped));
        }

        // InstanceStatus is applied as a post-filter against today's instance when requested
        var list = await q.OrderBy(t => t.Title).ToListAsync();

        if (filter.InstanceStatus.HasValue)
        {
            var today = DateTime.Today;
            var status = filter.InstanceStatus.Value;
            list = list.Where(t =>
            {
                var inst = t.Instances?.FirstOrDefault(i => i.ScheduledDate.Date == today);
                return inst != null && inst.Status == status;
            }).ToList();
        }

        return list;
    }

    public async Task RescheduleTaskAsync(Guid taskId, Guid? instanceId, DateTime newDate)
    {
        var targetDay = newDate.Date;
        await using var db = CreateDb();
        var task = await db.Tasks
            .Include(t => t.Instances)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return;

        DateTime? previousDate = null;
        if (instanceId.HasValue && instanceId.Value != Guid.Empty)
        {
            var instTarget = task.Instances.FirstOrDefault(i => i.Id == instanceId.Value);
            if (instTarget != null)
                previousDate = instTarget.ScheduledDate.Date;
        }
        if (!previousDate.HasValue)
        {
            previousDate = task.Deadline?.Date ?? task.StartDate?.Date ?? DateTime.Today;
        }

        if (targetDay > previousDate.Value)
        {
            task.DeferredCount++;
        }

        if (task.Type == TaskType.OneTime)
        {
            var newDeadline = targetDay.Add(task.Deadline?.TimeOfDay ?? TimeSpan.FromHours(21));
            task.Deadline = newDeadline;
            task.StartDate = targetDay;

            TaskInstance? inst = null;
            if (instanceId.HasValue && instanceId.Value != Guid.Empty)
            {
                inst = task.Instances.FirstOrDefault(i => i.Id == instanceId.Value);
            }
            if (inst == null)
            {
                inst = task.Instances.FirstOrDefault(i => i.Status != CompletionStatus.Completed)
                       ?? task.Instances.FirstOrDefault();
            }

            var existingOnTarget = task.Instances.FirstOrDefault(i => i.ScheduledDate.Date == targetDay);
            if (inst != null)
            {
                if (existingOnTarget == null || existingOnTarget.Id == inst.Id)
                {
                    inst.ScheduledDate = targetDay;
                    inst.Status = targetDay < DateTime.Today ? CompletionStatus.Overdue : CompletionStatus.Pending;
                }
            }
            else if (existingOnTarget == null)
            {
                db.TaskInstances.Add(new TaskInstance
                {
                    Id = Guid.NewGuid(),
                    TaskId = task.Id,
                    ScheduledDate = targetDay,
                    Status = targetDay < DateTime.Today ? CompletionStatus.Overdue : CompletionStatus.Pending
                });
            }
        }
        else
        {
            if (instanceId.HasValue && instanceId.Value != Guid.Empty)
            {
                var inst = task.Instances.FirstOrDefault(i => i.Id == instanceId.Value);
                var existingOnTarget = task.Instances.FirstOrDefault(i => i.ScheduledDate.Date == targetDay && i.Id != inst?.Id);
                if (inst != null && existingOnTarget == null)
                {
                    inst.ScheduledDate = targetDay;
                    inst.Status = targetDay < DateTime.Today ? CompletionStatus.Overdue : CompletionStatus.Pending;
                }
            }
        }

        await db.SaveChangesAsync();
    }

    public async Task UpdateTaskNotesAsync(Guid taskId, string? notes)
    {
        await using var db = CreateDb();
        var task = await db.Tasks.FindAsync(taskId);
        if (task == null) return;
        task.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        await db.SaveChangesAsync();
    }

    public async Task<int> PurgeArchivedTasksAsync()
    {
        await using var db = CreateDb();
        var archivedTasks = await db.Tasks
            .Where(t => t.IsArchived)
            .ToListAsync();

        if (!archivedTasks.Any()) return 0;

        var taskIds = archivedTasks.Select(t => t.Id).ToList();

        var dependenciesToRemove = await db.TaskDependencies
            .Where(d => taskIds.Contains(d.PrerequisiteTaskId) || taskIds.Contains(d.DependentTaskId))
            .ToListAsync();

        if (dependenciesToRemove.Any())
        {
            db.TaskDependencies.RemoveRange(dependenciesToRemove);
        }

        db.Tasks.RemoveRange(archivedTasks);
        await db.SaveChangesAsync();

        return archivedTasks.Count;
    }



    public async Task WipeAllTaskDataAsync()
    {
        await using var db = CreateDb();
        await using var tx = await db.Database.BeginTransactionAsync();

        // Remove in order to satisfy FK constraints or just clear tables
        db.TaskDependencies.RemoveRange(db.TaskDependencies);
        db.TaskTags.RemoveRange(db.TaskTags);
        db.Reminders.RemoveRange(db.Reminders);
        db.TaskInstances.RemoveRange(db.TaskInstances);
        db.RecurrenceRules.RemoveRange(db.RecurrenceRules);
        db.Tasks.RemoveRange(db.Tasks);
        db.Tags.RemoveRange(db.Tags);

        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
