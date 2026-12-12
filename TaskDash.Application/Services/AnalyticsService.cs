using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class AnalyticsService : IAnalyticsService
{
    private readonly IDbContextFactory<TaskDashDbContext> _dbFactory;

    public AnalyticsService(IDbContextFactory<TaskDashDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    private TaskDashDbContext CreateDb() => _dbFactory.CreateDbContext();

    public async Task<PeriodSummary> GetSummaryAsync(DateTime? from = null, DateTime? to = null)
    {
        await using var db = CreateDb();
        var start = (from ?? DateTime.Today.AddDays(-30)).Date;
        var end = (to ?? DateTime.Today).Date;
        var today = DateTime.Today;

        var instances = await db.TaskInstances
            .Include(i => i.Task)
            .Where(i => i.ScheduledDate.Date >= start
                        && i.ScheduledDate.Date <= end
                        && !i.Task.IsArchived)
            .ToListAsync();

        var scheduled = instances.Count;
        var completed = instances.Count(i =>
            i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate);
        var overdue = instances.Count(i => i.Status == CompletionStatus.Overdue);

        var activeDefs = await db.Tasks.CountAsync(t => !t.IsArchived);
        var todayInstances = instances.Where(i => i.ScheduledDate.Date == today).ToList();

        return new PeriodSummary
        {
            TasksScheduled = scheduled,
            TasksCompleted = completed,
            OverdueCount = overdue,
            ActiveTaskDefinitions = activeDefs,
            ScheduledToday = todayInstances.Count,
            CompletedToday = todayInstances.Count(i =>
                i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate)
        };
    }

    public async Task<IReadOnlyList<DailyStat>> GetDailyStatsAsync(DateTime from, DateTime to)
    {
        await using var db = CreateDb();
        var start = from.Date;
        var end = to.Date;

        var instances = await db.TaskInstances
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
                Completed = list.Count(i =>
                    i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate)
            });
        }
        return result;
    }

    public async Task<IReadOnlyDictionary<string, double>> GetCategoryCompletionRatesAsync(
        DateTime from, DateTime to)
    {
        await using var db = CreateDb();
        var start = from.Date;
        var end = to.Date;

        var instances = await db.TaskInstances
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
                    return g.Count(i =>
                        i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate)
                        * 100.0 / total;
                });
    }

    public async Task<StatusDistribution> GetStatusDistributionAsync(DateTime from, DateTime to)
    {
        await using var db = CreateDb();
        var start = from.Date;
        var end = to.Date;
        var instances = await db.TaskInstances
            .Include(i => i.Task)
            .Where(i => i.ScheduledDate.Date >= start
                        && i.ScheduledDate.Date <= end
                        && !i.Task.IsArchived)
            .ToListAsync();

        var dist = new StatusDistribution();
        foreach (var i in instances)
        {
            switch (i.Status)
            {
                case CompletionStatus.Completed:
                case CompletionStatus.CompletedLate:
                    dist.Completed++;
                    break;
                case CompletionStatus.Overdue:
                    dist.Overdue++;
                    break;
                case CompletionStatus.Skipped:
                    dist.Skipped++;
                    break;
                default:
                    dist.Pending++;
                    break;
            }
        }
        return dist;
    }

    public async Task<IReadOnlyList<WeekdayProductivity>> GetWeekdayProductivityAsync(
        DateTime from, DateTime to)
    {
        await using var db = CreateDb();
        var start = from.Date;
        var end = to.Date;
        var instances = await db.TaskInstances
            .Include(i => i.Task)
            .Where(i => i.ScheduledDate.Date >= start
                        && i.ScheduledDate.Date <= end
                        && !i.Task.IsArchived)
            .ToListAsync();

        var byDay = instances
            .GroupBy(i => i.ScheduledDate.Date)
            .ToDictionary(
                g => g.Key,
                g => g.Count(i =>
                    i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate));

        var names = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        var buckets = Enumerable.Range(0, 7).Select(_ => new List<int>()).ToArray();

        for (var d = start; d <= end; d = d.AddDays(1))
        {
            var idx = ((int)d.DayOfWeek + 6) % 7; // Monday = 0
            byDay.TryGetValue(d, out var completed);
            buckets[idx].Add(completed);
        }

        var result = new List<WeekdayProductivity>();
        for (int i = 0; i < 7; i++)
        {
            var samples = buckets[i];
            result.Add(new WeekdayProductivity
            {
                WeekdayIndex = i,
                WeekdayName = names[i],
                SampleDays = samples.Count,
                AverageCompleted = samples.Count == 0 ? 0 : samples.Average()
            });
        }
        return result;
    }
}
