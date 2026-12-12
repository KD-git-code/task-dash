using TaskDash.Application.Interfaces;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Interface/module contract tests — ITaskService / IPlanningService "API" surface.
/// </summary>
public class TaskServiceContractTests
{
    [Fact]
    public async Task ITaskService_CreateGetUpdateDelete_Lifecycle()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            ITaskService svc = new TaskService(factory, new RecurrenceEngine(factory));

            var created = await svc.CreateTaskAsync(new TaskItem
            {
                Title = "Lifecycle",
                Type = TaskType.OneTime,
                Priority = Priority.Normal,
                CategoryId = TestDataSeeder.CatPersonalId
            });
            Assert.NotEqual(Guid.Empty, created.Id);

            var got = await svc.GetTaskByIdAsync(created.Id);
            Assert.NotNull(got);
            Assert.Equal("Lifecycle", got!.Title);

            got.Title = "Lifecycle-updated";
            await svc.UpdateTaskAsync(got);

            var got2 = await svc.GetTaskByIdAsync(created.Id);
            Assert.Equal("Lifecycle-updated", got2!.Title);

            await svc.ArchiveTaskAsync(created.Id);
            var archived = await svc.GetTaskByIdAsync(created.Id);
            Assert.True(archived!.IsArchived);

            await svc.DeleteTaskAsync(created.Id);
            Assert.Null(await svc.GetTaskByIdAsync(created.Id));
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task IPlanningService_GetInstancesForWeek_IsCallableAfterEdits()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            await TestDataSeeder.SeedAsync(ctx);
            ITaskService tasks = new TaskService(factory, new RecurrenceEngine(factory));
            IPlanningService planning = new PlanningService(factory, tasks);

            var one = (await tasks.GetActiveTasksAsync()).First();
            one.Title = one.Title + " (edited)";
            await tasks.UpdateTaskAsync(one);

            var weekStart = DateTime.Today.AddDays(-((int)DateTime.Today.DayOfWeek + 6) % 7);
            var instances = await planning.GetInstancesForWeekAsync(weekStart);
            Assert.NotNull(instances);
            // Black-box invariant: no null Task navigations for UI binding
            Assert.All(instances, i => Assert.NotNull(i.Task));
        }
        finally
        {
            conn.Dispose();
            
        }
    }
}
