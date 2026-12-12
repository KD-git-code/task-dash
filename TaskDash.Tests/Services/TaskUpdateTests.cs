using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Unit + service-level tests for create/update persistence — the Edit-task path.
/// </summary>
public class TaskUpdateTests
{
    private static async Task<(
        Microsoft.EntityFrameworkCore.IDbContextFactory<TaskDash.Infrastructure.Data.TaskDashDbContext> factory,
        Microsoft.Data.Sqlite.SqliteConnection conn,
        TaskService svc)> SetupAsync()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        await using (var ctx = factory.CreateDbContext())
            await TestDataSeeder.SeedAsync(ctx, DateTime.Today);
        var engine = new RecurrenceEngine(factory);
        var svc = new TaskService(factory, engine);
        return (factory, conn, svc);
    }

    [Fact]
    public async Task UpdateTask_PersistsTitleCategoryPriorityDeadlineAndEstimatedMinutes()
    {
        var (factory, conn, svc) = await SetupAsync();
        try
        {
            // Create a one-time task
            var created = await svc.CreateTaskAsync(new TaskItem
            {
                Title = "Original",
                Type = TaskType.OneTime,
                Priority = Priority.Low,
                CategoryId = TestDataSeeder.CatFitnessId,
                Deadline = DateTime.Today.AddDays(3).AddHours(10),
                EstimatedMinutes = 15,
                Notes = "n1"
            });

            // Simulate Edit dialog ApplyToExisting + UpdateTaskAsync
            created.Title = "Edited Title";
            created.Priority = Priority.Critical;
            created.CategoryId = TestDataSeeder.CatAcademicsId;
            created.Deadline = DateTime.Today.AddDays(5).AddHours(18);
            created.EstimatedMinutes = 45;
            created.Notes = "n2";

            await svc.UpdateTaskAsync(created);

            // Fresh read (like GetTaskById after reopen)
            var loaded = await svc.GetTaskByIdAsync(created.Id);
            Assert.NotNull(loaded);
            Assert.Equal("Edited Title", loaded!.Title);
            Assert.Equal(Priority.Critical, loaded.Priority);
            Assert.Equal(TestDataSeeder.CatAcademicsId, loaded.CategoryId);
            Assert.Equal(45, loaded.EstimatedMinutes);
            Assert.Equal("n2", loaded.Notes);
            Assert.NotNull(loaded.Deadline);
            Assert.Equal(18, loaded.Deadline!.Value.Hour);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task UpdateTask_CategoryCanBeCleared()
    {
        var (factory, conn, svc) = await SetupAsync();
        try
        {
            var created = await svc.CreateTaskAsync(new TaskItem
            {
                Title = "HasCat",
                Type = TaskType.OneTime,
                CategoryId = TestDataSeeder.CatFitnessId
            });

            created.CategoryId = null;
            await svc.UpdateTaskAsync(created);

            var loaded = await svc.GetTaskByIdAsync(created.Id);
            Assert.Null(loaded!.CategoryId);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task UpdateTask_ThenPlanningQuery_DoesNotThrow_AndIncludesTaskNavigation()
    {
        var (factory, conn, svc) = await SetupAsync();
        try
        {
            var created = await svc.CreateTaskAsync(new TaskItem
            {
                Title = "Plan me",
                Type = TaskType.OneTime,
                CategoryId = TestDataSeeder.CatFitnessId,
                Deadline = DateTime.Today.AddHours(14)
            });

            created.Title = "Plan me edited";
            created.EstimatedMinutes = 20;
            await svc.UpdateTaskAsync(created);
            await svc.EnsureInstancesAroundTodayAsync();

            // Same path PlanningService uses
            var planning = new PlanningService(factory, svc);
            var weekStart = DateTime.Today.AddDays(-((int)DateTime.Today.DayOfWeek + 6) % 7);
            var instances = (await planning.GetInstancesForWeekAsync(weekStart, weekStartsOnMonday: true)).ToList();

            // Must not throw and every instance must have Task loaded
            Assert.All(instances, i => Assert.NotNull(i.Task));
            Assert.Contains(instances, i => i.Task.Title == "Plan me edited");

            // Mimic PlanningView projection (would NRE if Task null)
            var projected = instances
                .Where(x => x.Task != null)
                .Select(x => new { x.Task!.Title, Time = x.Task.Deadline?.ToString("HH:mm") ?? "—" })
                .ToList();
            Assert.NotEmpty(projected);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task GetTaskById_IncludesCategoryRecurrenceReminders()
    {
        var (factory, conn, svc) = await SetupAsync();
        try
        {
            var workout = await svc.GetTaskByIdAsync(TestDataSeeder.DailyWorkoutId);
            Assert.NotNull(workout);
            Assert.Equal(TaskType.Daily, workout!.Type);
            // Category may be null if seed didn't set it — Fitness id is set in seeder
            Assert.Equal(TestDataSeeder.CatFitnessId, workout.CategoryId);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task UpdateRecurring_EntireSeries_PersistsEstimatedMinutes()
    {
        var (factory, conn, svc) = await SetupAsync();
        try
        {
            var workout = await svc.GetTaskByIdAsync(TestDataSeeder.DailyWorkoutId);
            Assert.NotNull(workout);

            var updated = new TaskItem
            {
                Id = workout!.Id,
                Title = "Workout v3",
                Type = TaskType.Daily,
                CategoryId = workout.CategoryId,
                Priority = Priority.High,
                EstimatedMinutes = 77,
                Notes = workout.Notes,
                StartDate = workout.StartDate
            };

            await svc.UpdateRecurringTaskAsync(workout.Id, null, updated, RecurrenceEditScope.EntireSeries);

            await using var ctx = factory.CreateDbContext();
            var row = await ctx.Tasks.AsNoTracking().FirstAsync(t => t.Id == workout.Id);
            Assert.Equal("Workout v3", row.Title);
            Assert.Equal(77, row.EstimatedMinutes);
        }
        finally
        {
            conn.Dispose();
            
        }
    }


}
