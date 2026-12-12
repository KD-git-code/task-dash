using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Daily/recurring tasks must not flood overdue from before series start,
/// and dashboard overdue is limited to the current week for recurring types.
/// </summary>
public class RecurringDisplayScopeTests
{
    [Fact]
    public async Task CreateDaily_SetsStartDateToToday_AndNoPastInstances()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var svc = new TaskService(factory, new RecurrenceEngine(factory));
            var created = await svc.CreateTaskAsync(new TaskItem
            {
                Title = "Daily new",
                Type = TaskType.Daily,
                Priority = Priority.Normal
            });

            // Reload from DB — source of truth
            ctx.ChangeTracker.Clear();
            var row = await ctx.Tasks.AsNoTracking().FirstAsync(t => t.Id == created.Id);
            Assert.True(row.StartDate.HasValue, "Daily task must get StartDate on create");
            Assert.Equal(DateTime.Today, row.StartDate!.Value.Date);

            var past = await ctx.TaskInstances.CountAsync(i =>
                i.TaskId == created.Id && i.ScheduledDate.Date < DateTime.Today);
            Assert.Equal(0, past);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task GetOverdue_ExcludesRecurringOutsideCurrentWeek()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var engine = new RecurrenceEngine(factory);
            var svc = new TaskService(factory, engine);
            await using var ctx = factory.CreateDbContext();

            var daily = await svc.CreateTaskAsync(new TaskItem
            {
                Title = "Daily",
                Type = TaskType.Daily,
                StartDate = DateTime.Today.AddDays(-30),
                CreatedAt = DateTime.Today.AddDays(-30)
            });

            var weekStart = DateTime.Today.AddDays(-((int)DateTime.Today.DayOfWeek + 6) % 7);
            var oldDate = DateTime.Today.AddDays(-20);

            // Only insert dates that CreateTask did not already materialise
            async Task EnsureInstance(DateTime day, CompletionStatus status)
            {
                var exists = await ctx.TaskInstances.AnyAsync(i =>
                    i.TaskId == daily.Id && i.ScheduledDate.Date == day.Date);
                if (exists)
                {
                    var inst = await ctx.TaskInstances.FirstAsync(i =>
                        i.TaskId == daily.Id && i.ScheduledDate.Date == day.Date);
                    inst.Status = status;
                }
                else
                {
                    ctx.TaskInstances.Add(new TaskInstance
                    {
                        Id = Guid.NewGuid(),
                        TaskId = daily.Id,
                        ScheduledDate = day.Date,
                        Status = status
                    });
                }
            }

            await EnsureInstance(oldDate, CompletionStatus.Overdue);
            if (weekStart < DateTime.Today)
                await EnsureInstance(weekStart, CompletionStatus.Overdue);

            await ctx.SaveChangesAsync();

            var overdue = (await svc.GetOverdueInstancesAsync())
                .Where(i => i.TaskId == daily.Id)
                .ToList();

            Assert.All(overdue, i => Assert.True(i.ScheduledDate.Date >= weekStart));
            Assert.DoesNotContain(overdue, i => i.ScheduledDate.Date == oldDate);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task UpdateRecurring_EntireSeries_PersistsEstimatedMinutes()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            await TestDataSeeder.SeedAsync(ctx, DateTime.Today);
            var svc = new TaskService(factory, new RecurrenceEngine(factory));
            var workout = await svc.GetTaskByIdAsync(TestDataSeeder.DailyWorkoutId);
            Assert.NotNull(workout);

            // Use the non-recurring update path first to prove column works, then entire-series
            workout!.EstimatedMinutes = 55;
            workout.Title = "Workout v2";
            await svc.UpdateTaskAsync(workout);

            ctx.ChangeTracker.Clear();
            var row = await ctx.Tasks.AsNoTracking().FirstAsync(t => t.Id == workout.Id);
            Assert.Equal("Workout v2", row.Title);
            Assert.Equal(55, row.EstimatedMinutes);

            // Entire-series path
            var updated = new TaskItem
            {
                Id = workout.Id,
                Title = "Workout v3",
                Type = TaskType.Daily,
                CategoryId = workout.CategoryId,
                Priority = Priority.High,
                EstimatedMinutes = 77,
                Notes = workout.Notes,
                StartDate = row.StartDate
            };
            await svc.UpdateRecurringTaskAsync(workout.Id, null, updated, RecurrenceEditScope.EntireSeries);

            ctx.ChangeTracker.Clear();
            row = await ctx.Tasks.AsNoTracking().FirstAsync(t => t.Id == workout.Id);
            Assert.Equal("Workout v3", row.Title);
            Assert.Equal(77, row.EstimatedMinutes);
        }
        finally
        {
            conn.Dispose();
            
        }
    }
}
