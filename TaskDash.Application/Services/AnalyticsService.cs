using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class AnalyticsService : IAnalyticsService
{
    private readonly TaskDashDbContext _db;

    public AnalyticsService(TaskDashDbContext db)
    {
        _db = db;
    }

    public async Task<PeriodSummary> GetSummaryAsync(DateTime? from = null, DateTime? to = null)
    {
        var start = (from ?? DateTime.Today.AddDays(-30)).Date;
        var end = (to ?? DateTime.Today).Date;
        var today = DateTime.Today;

        var instances = await _db.TaskInstances
            .Include(i => i.Task)
            .Where(i => i.ScheduledDate.Date >= start
                        && i.ScheduledDate.Date <= end
                        && !i.Task.IsArchived)
            .ToListAsync();

        var scheduled = instances.Count;
        var completed = instances.Count(i => (i.Status == CompletionStatus.Completed || i.Status == CompletionStatus.CompletedLate));

        var overdue = await _db.TaskInstances
            .Include(i => i.Task)
            .CountAsync(i => i.ScheduledDate.Date < today
                             && i.Status != CompletionStatus.Completed
                             && i.Status != CompletionStatus.CompletedLate
                             && i.Status != CompletionStatus.Skipped
                             && !i.Task.IsArchived);

        var activeDefs = await _db.Tasks.CountAsync(t => !t.IsArchived);

        var todayInstances = instances.Where(i => i.ScheduledDate.Date == today).ToList();

        return new PeriodSummary
        {
            TasksScheduled = scheduled,
            TasksCompleted = completed,
            OverdueCount = overdue,
            ActiveTaskDefinitions = activeDefs,
            ScheduledToday = todayInstances.Count,
            CompletedToday = todayInstances.Count(i => (i.Status == CompletionStatus.Completed || i.Status == CompletionStatus.CompletedLate))
        };
    }

    public async Task<IReadOnlyList<DailyStat>> GetDailyStatsAsync(DateTime from, DateTime to)
    {
        var start = from.Date;
        var end = to.Date;

        var instances = await _db.TaskInstances
            .Include(i => i.Task)
            .Where(i => i.ScheduledDate.Date >= start
                        && i.ScheduledDate.Date <= end
                        && !i.Task.IsArchived)
            .ToListAsync();

        var byDay = instances
            .GroupBy(i => i.ScheduledDate.Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<DailyStat>();
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            byDay.TryGetValue(d, out var list);
            list ??= new List<TaskInstance>();
            result.Add(new DailyStat
            {
                Date = d,
                Scheduled = list.Count,
                Completed = list.Count(i => (i.Status == CompletionStatus.Completed || i.Status == CompletionStatus.CompletedLate))
            });
        }
        return result;
    }

    public async Task<IReadOnlyDictionary<string, double>> GetCategoryCompletionRatesAsync(DateTime from, DateTime to)
    {
        var start = from.Date;
        var end = to.Date;

        var instances = await _db.TaskInstances
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Where(i => i.ScheduledDate.Date >= start
                        && i.ScheduledDate.Date <= end
                        && !i.Task.IsArchived)
            .ToListAsync();

        return instances
            .GroupBy(i => i.Task.Category?.Name ?? "Uncategorized")
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var total = g.Count();
                    if (total == 0) return 0.0;
                    return g.Count(i => (i.Status == CompletionStatus.Completed || i.Status == CompletionStatus.CompletedLate)) * 100.0 / total;
                });
    }
}
