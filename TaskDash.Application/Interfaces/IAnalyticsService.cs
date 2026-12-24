namespace TaskDash.Application.Interfaces;

public class DailyStat
{
    public DateTime Date { get; set; }
    public int Scheduled { get; set; }
    public int Completed { get; set; }
    public double CompletionRate => Scheduled == 0 ? 0 : (double)Completed / Scheduled * 100;
}

public class PeriodSummary
{
    public int TasksScheduled { get; set; }
    public int TasksCompleted { get; set; }
    public double CompletionRate => TasksScheduled == 0 ? 0 : (double)TasksCompleted / TasksScheduled * 100;
    public int OverdueCount { get; set; }
    public int ActiveTaskDefinitions { get; set; }
    public int CompletedToday { get; set; }
    public int ScheduledToday { get; set; }
}

public class StatusDistribution
{
    public int Completed { get; set; }
    public int Pending { get; set; }
    public int Overdue { get; set; }
    public int Skipped { get; set; }
    public int Total => Completed + Pending + Overdue + Skipped;
}

public class WeekdayProductivity
{
    /// <summary>0 = Monday … 6 = Sunday</summary>
    public int WeekdayIndex { get; set; }
    public string WeekdayName { get; set; } = "";
    public double AverageCompleted { get; set; }
    public int SampleDays { get; set; }
}

public class AnalyticsInsights
{
    /// <summary>Consecutive days ending today (or yesterday) with at least 1 completed task.</summary>
    public int CurrentStreakDays { get; set; }
    /// <summary>Longest consecutive streak of days with at least 1 completed task in history.</summary>
    public int BestStreakDays { get; set; }
    public string BusiestWeekdayName { get; set; } = "—";
    public double BusiestWeekdayAverage { get; set; }
    public int CurrentPeriodCompleted { get; set; }
    public int PreviousPeriodCompleted { get; set; }
    /// <summary>Percentage change vs previous period, null when previous period had 0 completions.</summary>
    public double? PeriodCompletedDeltaPercent { get; set; }
    public double CurrentPeriodRate { get; set; }
    public double PreviousPeriodRate { get; set; }
    public int TotalFocusMinutes { get; set; }
    public int FocusSessionCount { get; set; }
    public double? EstimationBiasPercent { get; set; }
}

public sealed class RecurringStreakItem
{
    public Guid TaskId { get; set; }
    public string Title { get; set; } = "";
    public string CategoryName { get; set; } = "General";
    public int CurrentStreak { get; set; }
    public int BestStreak { get; set; }
    public int CompletedLast30Days { get; set; }
    public int ScheduledLast30Days { get; set; }
    public double CompletionRate30d => ScheduledLast30Days == 0 ? 0 : CompletedLast30Days * 100.0 / ScheduledLast30Days;
}

public interface IAnalyticsService
{
    Task<PeriodSummary> GetSummaryAsync(DateTime? from = null, DateTime? to = null);
    Task<IReadOnlyList<DailyStat>> GetDailyStatsAsync(DateTime from, DateTime to);
    Task<IReadOnlyDictionary<string, double>> GetCategoryCompletionRatesAsync(DateTime from, DateTime to);
    Task<StatusDistribution> GetStatusDistributionAsync(DateTime from, DateTime to);
    Task<IReadOnlyList<WeekdayProductivity>> GetWeekdayProductivityAsync(DateTime from, DateTime to);
    Task<AnalyticsInsights> GetInsightsAsync(int periodDays = 30);
    Task<IReadOnlyList<RecurringStreakItem>> GetRecurringStreaksAsync();
}
