using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public interface IPlanningService
{
    Task<IReadOnlyList<TaskInstance>> GetInstancesForMonthAsync(int year, int month);
    Task<IReadOnlyList<TaskInstance>> GetInstancesForWeekAsync(DateTime anyDayInWeek, bool weekStartsOnMonday = true);
}
