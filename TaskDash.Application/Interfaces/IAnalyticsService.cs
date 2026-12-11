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

public interface IAnalyticsService
{
    Task<PeriodSummary> GetSummaryAsync(DateTime? from = null, DateTime? to = null);
    Task<IReadOnlyList<DailyStat>> GetDailyStatsAsync(DateTime from, DateTime to);
    Task<IReadOnlyDictionary<string, double>> GetCategoryCompletionRatesAsync(DateTime from, DateTime to);
    Task<StatusDistribution> GetStatusDistributionAsync(DateTime from, DateTime to);
    Task<IReadOnlyList<WeekdayProductivity>> GetWeekdayProductivityAsync(DateTime from, DateTime to);
}
