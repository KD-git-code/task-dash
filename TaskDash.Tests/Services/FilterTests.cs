using TaskDash.Application.Interfaces;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

public class FilterTests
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
    public async Task Filter_ByCategory()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var results = (await svc.FilterTasksAsync(new TaskFilter
            {
                CategoryId = TestDataSeeder.CatFitnessId
            })).ToList();

            Assert.All(results, t => Assert.Equal(TestDataSeeder.CatFitnessId, t.CategoryId));
            Assert.Contains(results, t => t.Id == TestDataSeeder.DailyWorkoutId);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public async Task Filter_ByPriority()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var results = (await svc.FilterTasksAsync(new TaskFilter
            {
                Priority = Priority.Critical
            })).ToList();

            Assert.All(results, t => Assert.Equal(Priority.Critical, t.Priority));
            Assert.Contains(results, t => t.Id == TestDataSeeder.OneTimeAssignmentId);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public async Task Filter_ByType_Recurring()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var results = (await svc.FilterTasksAsync(new TaskFilter
            {
                IsRecurring = true
            })).ToList();

            Assert.All(results, t => Assert.True(t.Type == TaskType.Daily || t.Type == TaskType.CustomRecurring));
            Assert.DoesNotContain(results, t => t.Id == TestDataSeeder.OneTimeAssignmentId);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public async Task Filter_ByTag()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var results = (await svc.FilterTasksAsync(new TaskFilter
            {
                Tag = "ML"
            })).ToList();

            Assert.Contains(results, t => t.Id == TestDataSeeder.OneTimeAssignmentId);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public async Task Filter_Combined_CategoryAndPriority()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var results = (await svc.FilterTasksAsync(new TaskFilter
            {
                CategoryId = TestDataSeeder.CatAcademicsId,
                Priority = Priority.Critical
            })).ToList();

            Assert.Single(results);
            Assert.Equal(TestDataSeeder.OneTimeAssignmentId, results[0].Id);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public async Task Filter_SearchText()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            var results = (await svc.FilterTasksAsync(new TaskFilter
            {
                SearchText = "workout"
            })).ToList();

            Assert.Contains(results, t => t.Id == TestDataSeeder.DailyWorkoutId);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }
}
