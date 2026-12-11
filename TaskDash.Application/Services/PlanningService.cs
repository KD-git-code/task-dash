using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class PlanningService : IPlanningService
{
    private readonly TaskDashDbContext _db;
    private readonly ITaskService _taskService;

    public PlanningService(TaskDashDbContext db, ITaskService taskService)
    {
        _db = db;
        _taskService = taskService;
    }

    public async Task<IReadOnlyList<TaskInstance>> GetInstancesForMonthAsync(int year, int month)
    {
        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);

        var expand = false;
        try
        {
            var settings = await _db.AppSettings.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == TaskDash.Domain.Entities.AppSettings.DefaultId);
            expand = settings?.CalendarExpandRecurring ?? false;
        }
        catch { /* older DBs */ }

        await _taskService.EnsureInstancesForMonthAsync(year, month, expand);

        var list = await _db.TaskInstances
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Where(i => i.Task != null
                        && i.ScheduledDate.Date >= start.Date
                        && i.ScheduledDate.Date <= end.Date
                        && !i.Task!.IsArchived)
            .OrderBy(i => i.ScheduledDate)
            .ThenBy(i => i.Task!.Title)
            .ToListAsync();

        // When expand is off, only the real current month shows recurring/daily instances
        if (!expand)
        {
            var now = DateTime.Today;
            if (year != now.Year || month != now.Month)
            {
                list = list.Where(i =>
                    i.Task!.Type == TaskType.OneTime).ToList();
            }
        }

        return list;
    }

    public async Task<IReadOnlyList<TaskInstance>> GetInstancesForWeekAsync(DateTime anyDayInWeek, bool weekStartsOnMonday = true)
    {
        var d = anyDayInWeek.Date;
        int diff = weekStartsOnMonday
            ? ((int)d.DayOfWeek + 6) % 7
            : (int)d.DayOfWeek;
        var start = d.AddDays(-diff);
        var end = start.AddDays(6);

        await _taskService.EnsureInstancesAroundTodayAsync(
            daysBack: Math.Max(0, (DateTime.Today - start).Days) + 2,
            daysForward: Math.Max(0, (end - DateTime.Today).Days) + 2);

        return await _db.TaskInstances
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .Where(i => i.Task != null
                        && i.ScheduledDate.Date >= start
                        && i.ScheduledDate.Date <= end
                        && !i.Task!.IsArchived)
            .OrderBy(i => i.ScheduledDate)
            .ThenBy(i => i.Task!.Title)
            .ToListAsync();
    }
}
