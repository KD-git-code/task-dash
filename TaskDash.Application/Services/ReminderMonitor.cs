using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class ReminderMonitor : IReminderMonitor
{
    private readonly IDbContextFactory<TaskDashDbContext> _dbFactory;

    public ReminderMonitor(IDbContextFactory<TaskDashDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    private TaskDashDbContext CreateDb() => _dbFactory.CreateDbContext();

    public async Task<IReadOnlyList<DueReminder>> GetDueRemindersAsync()
    {
        await using var db = CreateDb();
        var now = DateTime.Now;
        var today = now.Date;
        var result = new List<DueReminder>();

        var reminders = await db.Reminders
            .Include(r => r.Task)
            .Where(r => r.IsEnabled && !r.Task.IsArchived)
            .ToListAsync();

        foreach (var reminder in reminders)
        {
            if (reminder.SnoozeUntil.HasValue && now < reminder.SnoozeUntil.Value)
                continue;

            var task = reminder.Task;

            // Find relevant pending/overdue instances around today
            var instances = await db.TaskInstances
                .Where(i => i.TaskId == task.Id
                            && i.ScheduledDate.Date >= today.AddDays(-1)
                            && i.ScheduledDate.Date <= today.AddDays(1)
                            && i.Status != CompletionStatus.Completed
                            && i.Status != CompletionStatus.CompletedLate
                            && i.Status != CompletionStatus.Skipped)
                .ToListAsync();

            foreach (var instance in instances)
            {
                var dueAt = ResolveDueAt(task, instance);
                var fireAt = dueAt - reminder.OffsetBeforeDeadline;

                if (now < fireAt)
                    continue;

                // Don't re-fire for the same due moment (within the same day window)
                if (reminder.LastTriggeredAt.HasValue
                    && reminder.LastTriggeredAt.Value >= fireAt
                    && reminder.LastTriggeredAt.Value.Date >= fireAt.Date)
                    continue;

                var when = FormatWhen(dueAt, now);
                result.Add(new DueReminder
                {
                    ReminderId = reminder.Id,
                    TaskId = task.Id,
                    InstanceId = instance.Id,
                    TaskTitle = task.Title,
                    DueAt = dueAt,
                    Message = string.IsNullOrEmpty(when)
                        ? $"\"{task.Title}\" is due."
                        : $"\"{task.Title}\" is due {when}."
                });
            }
        }

        return result;
    }

    private static DateTime ResolveDueAt(TaskItem task, TaskInstance instance)
    {
        // Prefer explicit deadline (date+time) when present
        if (task.Deadline.HasValue)
        {
            if (task.Type == TaskType.OneTime)
                return task.Deadline.Value;
            // Recurring: use deadline's time-of-day on the instance date
            return instance.ScheduledDate.Date
                + task.Deadline.Value.TimeOfDay;
        }

        // Default: 21:00 on the scheduled day
        return instance.ScheduledDate.Date.AddHours(21);
    }

    private static string FormatWhen(DateTime dueAt, DateTime now)
    {
        var delta = dueAt - now;
        if (delta.TotalMinutes < -60)
            return "earlier";
        if (delta.TotalMinutes < 0)
            return "now";
        if (delta.TotalMinutes < 90)
            return $"in {(int)Math.Max(1, delta.TotalMinutes)} minutes";
        if (delta.TotalHours < 36)
            return $"at {dueAt:HH:mm}";
        return $"on {dueAt:d MMM}";
    }

    public async Task MarkTriggeredAsync(Guid reminderId)
    {
        await using var db = CreateDb();
        var r = await db.Reminders.FindAsync(reminderId);
        if (r == null) return;
        r.LastTriggeredAt = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task SnoozeAsync(Guid reminderId, TimeSpan duration)
    {
        await using var db = CreateDb();
        var r = await db.Reminders.FindAsync(reminderId);
        if (r == null) return;
        r.SnoozeUntil = DateTime.Now.Add(duration);
        r.LastTriggeredAt = DateTime.Now;
        await db.SaveChangesAsync();
    }
}
