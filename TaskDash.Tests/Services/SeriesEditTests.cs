using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

public class SeriesEditTests
{
    private static async Task<(TaskDash.Infrastructure.Data.TaskDashDbContext ctx, Microsoft.Data.Sqlite.SqliteConnection conn, TaskService svc)> SetupAsync()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        // Do not dispose ctx here — callers use it after SetupAsync returns.
        var ctx = factory.CreateDbContext();
        await TestDataSeeder.SeedAsync(ctx, DateTime.Today);
        var engine = new RecurrenceEngine(factory);
        var svc = new TaskService(factory, engine);
        return (ctx, conn, svc);
    }

    [Fact]
    public async Task Delete_ThisOccurrenceOnly_RemovesOnlyOneInstance()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var workoutId = TestDataSeeder.DailyWorkoutId;
            var instancesBefore = ctx.TaskInstances.Count(i => i.TaskId == workoutId);
            var one = ctx.TaskInstances.First(i => i.TaskId == workoutId && i.ScheduledDate.Date == DateTime.Today);

            await svc.DeleteRecurringAsync(workoutId, one.Id, RecurrenceEditScope.ThisOccurrenceOnly);

            ctx.ChangeTracker.Clear();
            var instancesAfter = ctx.TaskInstances.Count(i => i.TaskId == workoutId);
            Assert.Equal(instancesBefore - 1, instancesAfter);
            Assert.False(ctx.TaskInstances.Any(i => i.Id == one.Id));
            // Task definition still exists
            Assert.NotNull(await ctx.Tasks.FindAsync(workoutId));
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task Delete_ThisAndFuture_EndsSeriesAndRemovesFuture()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var workoutId = TestDataSeeder.DailyWorkoutId;
            var todayInst = ctx.TaskInstances.First(i => i.TaskId == workoutId && i.ScheduledDate.Date == DateTime.Today);

            await svc.DeleteRecurringAsync(workoutId, todayInst.Id, RecurrenceEditScope.ThisAndFuture);

            ctx.ChangeTracker.Clear();
            var futureCount = ctx.TaskInstances.Count(i =>
                i.TaskId == workoutId && i.ScheduledDate.Date >= DateTime.Today);
            Assert.Equal(0, futureCount);

            // Past instances remain
            var pastCount = ctx.TaskInstances.Count(i =>
                i.TaskId == workoutId && i.ScheduledDate.Date < DateTime.Today);
            Assert.True(pastCount > 0);
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task Delete_EntireSeries_ArchivesByDefault()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var workoutId = TestDataSeeder.DailyWorkoutId;
            await svc.DeleteRecurringAsync(workoutId, null, RecurrenceEditScope.EntireSeries, hardDelete: false);

            ctx.ChangeTracker.Clear();
            var task = await ctx.Tasks.FindAsync(workoutId);
            Assert.NotNull(task);
            Assert.True(task!.IsArchived);
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task Update_ThisOccurrenceOnly_CreatesDetachedOneTime()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var workoutId = TestDataSeeder.DailyWorkoutId;
            var todayInst = ctx.TaskInstances.First(i => i.TaskId == workoutId && i.ScheduledDate.Date == DateTime.Today);
            var updated = new TaskItem
            {
                Title = "Special workout today",
                Type = TaskType.OneTime,
                Priority = Priority.Critical,
                Notes = "Extra heavy day"
            };

            await svc.UpdateRecurringTaskAsync(workoutId, todayInst.Id, updated, RecurrenceEditScope.ThisOccurrenceOnly);

            ctx.ChangeTracker.Clear();
            // Original series no longer has today's instance
            Assert.False(ctx.TaskInstances.Any(i => i.TaskId == workoutId && i.ScheduledDate.Date == DateTime.Today));

            // A new one-time task exists with the new title
            var oneTime = ctx.Tasks.FirstOrDefault(t => t.Title == "Special workout today" && t.Type == TaskType.OneTime);
            Assert.NotNull(oneTime);
            Assert.True(ctx.TaskInstances.Any(i => i.TaskId == oneTime!.Id));
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }
}
