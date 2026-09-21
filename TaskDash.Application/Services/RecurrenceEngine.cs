using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class RecurrenceEngine : IRecurrenceEngine
{
    private readonly TaskDashDbContext _db;

    public RecurrenceEngine(TaskDashDbContext db)
    {
        _db = db;
    }

    public bool ShouldOccurOn(TaskItem task, DateTime date)
    {
        var d = date.Date;
        if (task.IsArchived) return false;

        switch (task.Type)
        {
            case TaskType.OneTime:
                // One-time: appear on the deadline date (or creation date if no deadline).
                // Allow past deadlines so overdue works correctly.
                if (task.Deadline.HasValue)
                    return task.Deadline.Value.Date == d;
                var created = task.CreatedAt.Date;
                var start = task.StartDate?.Date ?? created;
                return start == d;

            case TaskType.Daily:
            {
                var seriesStart = task.StartDate?.Date ?? task.CreatedAt.Date;
                return d >= seriesStart;
            }

            case TaskType.CustomRecurring:
            {
                var seriesStart = task.StartDate?.Date ?? task.CreatedAt.Date;
                if (d < seriesStart) return false;
                return MatchesRecurrence(task.Recurrence, d, seriesStart);
            }

            default:
                return false;
        }
    }

    private static bool MatchesRecurrence(RecurrenceRule? rule, DateTime date, DateTime seriesStart)
    {
        if (rule == null) return false;
        if (rule.EndDate.HasValue && date > rule.EndDate.Value.Date) return false;

        switch (rule.Type)
        {
            case RecurrenceType.Daily:
                var daysSince = (date - seriesStart).Days;
                return daysSince >= 0 && daysSince % Math.Max(1, rule.Interval) == 0;

            case RecurrenceType.Weekly:
                if (string.IsNullOrWhiteSpace(rule.DaysOfWeek))
                    return date.DayOfWeek == DayOfWeek.Monday;
                var allowed = rule.DaysOfWeek
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(s => int.Parse(s))
                    .ToHashSet();
                return allowed.Contains((int)date.DayOfWeek);

            case RecurrenceType.Monthly:
                if (rule.DayOfMonth.HasValue)
                    return date.Day == rule.DayOfMonth.Value;
                return date.Day == seriesStart.Day;

            default:
                return false;
        }
    }

    public async Task GenerateInstancesAsync(TaskItem task, DateTime start, DateTime end, CancellationToken ct = default)
    {
        var from = start.Date;
        var to = end.Date;

        var existing = await _db.TaskInstances
            .Where(i => i.TaskId == task.Id && i.ScheduledDate >= from && i.ScheduledDate <= to)
            .Select(i => i.ScheduledDate.Date)
            .ToListAsync(ct);

        var existingSet = existing.ToHashSet();

        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (!ShouldOccurOn(task, d)) continue;
            if (existingSet.Contains(d)) continue;

            var status = d < DateTime.Today
                ? CompletionStatus.Overdue
                : CompletionStatus.Pending;

            _db.TaskInstances.Add(new TaskInstance
            {
                TaskId = task.Id,
                ScheduledDate = d,
                Status = status
            });
        }

        await _db.SaveChangesAsync(ct);
    }
}
