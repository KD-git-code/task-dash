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
        var (ctx, conn) = TestDbFactory.CreateSqliteInMemory();
        await TestDataSeeder.SeedAsync(ctx, DateTime.Today);
        var engine = new RecurrenceEngine(ctx);
        var svc = new TaskService(ctx, engine);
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

            var instancesAfter = ctx.TaskInstances.Count(i => i.TaskId == workoutId);
            Assert.Equal(instancesBefore - 1, instancesAfter);
            Assert.False(ctx.TaskInstances.Any(i => i.Id == one.Id));
            // Task definition still exists
            Assert.NotNull(await ctx.Tasks.FindAsync(workoutId));
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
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
            conn.Dispose();
            ctx.Dispose();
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

            var task = await ctx.Tasks.FindAsync(workoutId);
            Assert.NotNull(task);
            Assert.True(task!.IsArchived);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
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

            // Original series no longer has today's instance
            Assert.False(ctx.TaskInstances.Any(i => i.TaskId == workoutId && i.ScheduledDate.Date == DateTime.Today));

            // A new one-time task exists with the new title
            var oneTime = ctx.Tasks.FirstOrDefault(t => t.Title == "Special workout today" && t.Type == TaskType.OneTime);
            Assert.NotNull(oneTime);
            Assert.True(ctx.TaskInstances.Any(i => i.TaskId == oneTime!.Id));
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }
}
