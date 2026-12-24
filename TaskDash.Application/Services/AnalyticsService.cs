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
            .AsNoTracking()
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
            .AsNoTracking()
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
            .AsNoTracking()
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
            .AsNoTracking()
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
            .AsNoTracking()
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

    public async Task<AnalyticsInsights> GetInsightsAsync(int periodDays = 30)
    {
        periodDays = Math.Clamp(periodDays, 7, 365);
        await using var db = CreateDb();
        var today = DateTime.Today;
        var currStart = today.AddDays(-(periodDays - 1));
        var prevEnd = currStart.AddDays(-1);
        var prevStart = prevEnd.AddDays(-(periodDays - 1));

        // 1. Streak across all non-archived completed instances
        var completedDays = await db.TaskInstances
            .AsNoTracking()
            .Include(i => i.Task)
            .Where(i => !i.Task.IsArchived
                        && (i.Status == CompletionStatus.Completed || i.Status == CompletionStatus.CompletedLate))
            .Select(i => i.ScheduledDate.Date)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync();

        var daySet = completedDays.ToHashSet();
        int currentStreak = 0;
        var cursor = daySet.Contains(today) ? today : today.AddDays(-1);
        while (daySet.Contains(cursor))
        {
            currentStreak++;
            cursor = cursor.AddDays(-1);
        }

        int bestStreak = 0;
        int run = 0;
        DateTime? prev = null;
        foreach (var d in completedDays)
        {
            if (prev.HasValue && (d - prev.Value).Days == 1)
                run++;
            else
                run = 1;
            if (run > bestStreak) bestStreak = run;
            prev = d;
        }

        // 2. Period comparison
        var currSummary = await GetSummaryAsync(currStart, today);
        var prevSummary = await GetSummaryAsync(prevStart, prevEnd);
        double? deltaPct = prevSummary.TasksCompleted > 0
            ? (currSummary.TasksCompleted - prevSummary.TasksCompleted) * 100.0 / prevSummary.TasksCompleted
            : null;

        // 3. Busiest weekday
        var weekdays = await GetWeekdayProductivityAsync(currStart, today);
        var busiest = weekdays.OrderByDescending(w => w.AverageCompleted).FirstOrDefault();

        // 4. Focus Time KPI in Analytics
        var periodInstances = await db.TaskInstances
            .AsNoTracking()
            .Include(i => i.Task)
            .Where(i => i.ScheduledDate.Date >= currStart
                        && i.ScheduledDate.Date <= today
                        && !i.Task.IsArchived)
            .ToListAsync();

        int totalFocusMinutes = periodInstances.Sum(i => i.ActualMinutes ?? 0);
        int focusSessionCount = periodInstances.Count(i => (i.ActualMinutes ?? 0) > 0);

        double? estimationBiasPercent = null;
        var validBiasInstances = periodInstances
            .Where(i => i.ActualMinutes.HasValue && i.ActualMinutes > 0 && i.Task?.EstimatedMinutes > 0)
            .ToList();

        if (validBiasInstances.Count > 0)
        {
            double sumActual = validBiasInstances.Sum(i => i.ActualMinutes!.Value);
            double sumEstimated = validBiasInstances.Sum(i => i.Task!.EstimatedMinutes!.Value);
            if (sumEstimated > 0)
            {
                estimationBiasPercent = (sumActual - sumEstimated) * 100.0 / sumEstimated;
            }
        }

        return new AnalyticsInsights
        {
            CurrentStreakDays = currentStreak,
            BestStreakDays = bestStreak,
            BusiestWeekdayName = busiest is { AverageCompleted: > 0 } ? busiest.WeekdayName : "—",
            BusiestWeekdayAverage = busiest?.AverageCompleted ?? 0,
            CurrentPeriodCompleted = currSummary.TasksCompleted,
            PreviousPeriodCompleted = prevSummary.TasksCompleted,
            PeriodCompletedDeltaPercent = deltaPct,
            CurrentPeriodRate = currSummary.CompletionRate,
            PreviousPeriodRate = prevSummary.CompletionRate,
            TotalFocusMinutes = totalFocusMinutes,
            FocusSessionCount = focusSessionCount,
            EstimationBiasPercent = estimationBiasPercent
        };
    }

    public async Task<IReadOnlyList<RecurringStreakItem>> GetRecurringStreaksAsync()
    {
        await using var db = CreateDb();
        var today = DateTime.Today;
        var thirtyDaysAgo = today.AddDays(-29);

        var tasks = await db.Tasks
            .AsNoTracking()
            .Include(t => t.Category)
            .Include(t => t.Instances)
            .Where(t => !t.IsArchived && (t.Type == TaskType.Daily || t.Type == TaskType.CustomRecurring))
            .ToListAsync();

        var result = new List<RecurringStreakItem>();

        foreach (var task in tasks)
        {
            // Sort instances by ScheduledDate.Date up to today
            var validInstances = task.Instances
                .Where(i => i.ScheduledDate.Date <= today)
                .OrderBy(i => i.ScheduledDate.Date)
                .ToList();

            // 30 days counts
            var last30 = validInstances.Where(i => i.ScheduledDate.Date >= thirtyDaysAgo && i.ScheduledDate.Date <= today).ToList();
            var scheduledLast30 = last30.Count;
            var completedLast30 = last30.Count(i => i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate);

            // Calculate BestStreak: longest consecutive run of Completed/CompletedLate across scheduled instances
            int bestStreak = 0;
            int currentRun = 0;
            foreach (var inst in validInstances)
            {
                if (inst.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate)
                {
                    currentRun++;
                    if (currentRun > bestStreak) bestStreak = currentRun;
                }
                else
                {
                    currentRun = 0;
                }
            }

            // Calculate CurrentStreak:
            // starting from the most recent instance on or before today (skipping today if today is still Pending so today doesn't break yesterday's streak),
            // count consecutive scheduled instances with status Completed or CompletedLate.
            int currentStreak = 0;
            var instancesUpToToday = validInstances.Where(i => i.ScheduledDate.Date <= today).ToList();
            if (instancesUpToToday.Count > 0)
            {
                var mostRecent = instancesUpToToday.Last();
                int startIndex = instancesUpToToday.Count - 1;

                if (mostRecent.ScheduledDate.Date == today && mostRecent.Status == CompletionStatus.Pending)
                {
                    startIndex--;
                }

                for (int i = startIndex; i >= 0; i--)
                {
                    var inst = instancesUpToToday[i];
                    if (inst.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate)
                    {
                        currentStreak++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            result.Add(new RecurringStreakItem
            {
                TaskId = task.Id,
                Title = task.Title ?? "",
                CategoryName = task.Category?.Name ?? "General",
                CurrentStreak = currentStreak,
                BestStreak = bestStreak,
                CompletedLast30Days = completedLast30,
                ScheduledLast30Days = scheduledLast30
            });
        }

        return result
            .OrderByDescending(r => r.CurrentStreak)
            .ThenByDescending(r => r.BestStreak)
            .ThenBy(r => r.Title)
            .ToList();
    }
}
