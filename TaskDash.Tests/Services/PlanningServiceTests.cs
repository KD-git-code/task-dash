using TaskDash.Application.Services;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

public class PlanningServiceTests
{
    [Fact]
    public async Task GetInstancesForWeek_ReturnsOnlyNonArchived_WithTaskLoaded()
    {
        var (ctx, conn) = TestDbFactory.CreateSqliteInMemory();
        try
        {
            await TestDataSeeder.SeedAsync(ctx, DateTime.Today);
            var engine = new RecurrenceEngine(ctx);
            var taskSvc = new TaskService(ctx, engine);
            var planning = new PlanningService(ctx, taskSvc);

            var weekStart = DateTime.Today.AddDays(-((int)DateTime.Today.DayOfWeek + 6) % 7);
            var list = (await planning.GetInstancesForWeekAsync(weekStart)).ToList();

            Assert.All(list, i =>
            {
                Assert.NotNull(i.Task);
                Assert.False(i.Task!.IsArchived);
            });
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public async Task GetInstancesForWeek_EmptyWeekStillReturnsEmptyList_NotNull()
    {
        var (ctx, conn) = TestDbFactory.CreateSqliteInMemory();
        try
        {
            // No seed — empty DB except categories from HasData
            var engine = new RecurrenceEngine(ctx);
            var taskSvc = new TaskService(ctx, engine);
            var planning = new PlanningService(ctx, taskSvc);

            var farFuture = new DateTime(2099, 1, 5); // a Monday
            var list = await planning.GetInstancesForWeekAsync(farFuture);
            Assert.NotNull(list);
            Assert.Empty(list);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }
}
