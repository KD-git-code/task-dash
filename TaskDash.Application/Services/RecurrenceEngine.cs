using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class RecurrenceEngine : IRecurrenceEngine
{
    private readonly IDbContextFactory<TaskDashDbContext> _dbFactory;

    public RecurrenceEngine(IDbContextFactory<TaskDashDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    private TaskDashDbContext CreateDb() => _dbFactory.CreateDbContext();

    public bool ShouldOccurOn(TaskItem task, DateTime date)
    {
        var d = date.Date;
        if (task.IsArchived) return false;

        switch (task.Type)
        {
            case TaskType.OneTime:
                if (task.Deadline.HasValue)
                    return task.Deadline.Value.Date == d;
                var startOne = task.StartDate?.Date ?? task.CreatedAt.Date;
                return startOne == d;

            case TaskType.Daily:
            {
                var seriesStart = task.StartDate?.Date ?? task.CreatedAt.Date;
                if (d < seriesStart) return false;
                if (task.Recurrence != null && task.Recurrence.Type == RecurrenceType.Daily)
                {
                    var daysSince = (d - seriesStart).Days;
                    return daysSince % Math.Max(1, task.Recurrence.Interval) == 0;
                }
                return true;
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
            {
                var daysSince = (date - seriesStart).Days;
                return daysSince >= 0 && daysSince % Math.Max(1, rule.Interval) == 0;
            }

            case RecurrenceType.Weekly:
            {
                var weeksSince = (int)((date - seriesStart).TotalDays / 7);
                if (weeksSince % Math.Max(1, rule.Interval) != 0)
                    return false;

                if (string.IsNullOrWhiteSpace(rule.DaysOfWeek))
                    return date.DayOfWeek == seriesStart.DayOfWeek;

                var allowed = ParseDaysOfWeek(rule.DaysOfWeek);
                return allowed.Contains((int)date.DayOfWeek);
            }

            case RecurrenceType.Monthly:
            {
                var monthsSince = (date.Year - seriesStart.Year) * 12 + (date.Month - seriesStart.Month);
                if (monthsSince < 0 || monthsSince % Math.Max(1, rule.Interval) != 0)
                    return false;

                return rule.MonthlyMode switch
                {
                    MonthlyRecurrenceMode.LastWeekday =>
                        IsLastWeekdayOfMonth(date, rule.Weekday ?? (int)seriesStart.DayOfWeek),
                    _ => IsDayOfMonthMatch(date, rule.DayOfMonth ?? seriesStart.Day)
                };
            }

            default:
                return false;
        }
    }

    private static HashSet<int> ParseDaysOfWeek(string daysOfWeek)
    {
        return daysOfWeek
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.Parse(s))
            .Where(n => n is >= 0 and <= 6)
            .ToHashSet();
    }

    public static bool IsLastWeekdayOfMonth(DateTime date, int weekday)
    {
        if ((int)date.DayOfWeek != weekday) return false;
        var next = date.AddDays(7);
        return next.Month != date.Month;
    }

    public static bool IsDayOfMonthMatch(DateTime date, int dayOfMonth)
    {
        var lastDay = DateTime.DaysInMonth(date.Year, date.Month);
        var target = Math.Min(Math.Max(1, dayOfMonth), lastDay);
        return date.Day == target;
    }

    public async Task GenerateInstancesAsync(TaskItem task, DateTime start, DateTime end, CancellationToken ct = default)
    {
        await using var db = CreateDb();
        var from = start.Date;
        var to = end.Date;

        var existing = await db.TaskInstances
            .Where(i => i.TaskId == task.Id && i.ScheduledDate >= from && i.ScheduledDate <= to)
            .Select(i => i.ScheduledDate.Date)
            .ToListAsync(ct);

        var existingSet = existing.ToHashSet();

        var added = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (!ShouldOccurOn(task, d)) continue;
            if (existingSet.Contains(d)) continue;

            var status = d < DateTime.Today
                ? CompletionStatus.Overdue
                : CompletionStatus.Pending;

            db.TaskInstances.Add(new TaskInstance
            {
                TaskId = task.Id,
                ScheduledDate = d,
                Status = status
            });
            added++;
        }

        if (added > 0)
            await db.SaveChangesAsync(ct);
    }

    public DateTime? GetNextOccurrence(TaskItem task, DateTime from, int maxDaysToSearch = 366)
    {
        var d = from.Date;
        for (int i = 0; i < maxDaysToSearch; i++)
        {
            if (ShouldOccurOn(task, d))
                return d;
            d = d.AddDays(1);
        }
        return null;
    }
}
