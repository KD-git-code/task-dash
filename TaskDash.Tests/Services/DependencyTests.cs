using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

public class DependencyTests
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
    public async Task AddDependency_Works()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            await svc.AddDependencyAsync(TestDataSeeder.DependentTaskId, TestDataSeeder.ParentTaskId);

            var prereqs = await svc.GetPrerequisitesAsync(TestDataSeeder.DependentTaskId);
            Assert.Single(prereqs);
            Assert.Equal(TestDataSeeder.ParentTaskId, prereqs[0].Id);

            var dependents = await svc.GetDependentsAsync(TestDataSeeder.ParentTaskId);
            Assert.Single(dependents);
            Assert.Equal(TestDataSeeder.DependentTaskId, dependents[0].Id);
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task AddDependency_Self_Throws()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                svc.AddDependencyAsync(TestDataSeeder.ParentTaskId, TestDataSeeder.ParentTaskId));
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task AddDependency_Cycle_Throws()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            await svc.AddDependencyAsync(TestDataSeeder.DependentTaskId, TestDataSeeder.ParentTaskId);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                svc.AddDependencyAsync(TestDataSeeder.ParentTaskId, TestDataSeeder.DependentTaskId));
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task IsBlocked_WhenPrerequisiteIncomplete()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            // Make parent incomplete
            var parentInst = ctx.TaskInstances.First(i => i.TaskId == TestDataSeeder.ParentTaskId);
            parentInst.Status = CompletionStatus.Pending;
            parentInst.CompletedAt = null;
            await ctx.SaveChangesAsync();

            await svc.AddDependencyAsync(TestDataSeeder.DependentTaskId, TestDataSeeder.ParentTaskId);
            Assert.True(await svc.IsBlockedAsync(TestDataSeeder.DependentTaskId));
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task IsBlocked_FalseWhenPrerequisiteCompleted()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            // Parent is already completed in seeder
            await svc.AddDependencyAsync(TestDataSeeder.DependentTaskId, TestDataSeeder.ParentTaskId);
            Assert.False(await svc.IsBlockedAsync(TestDataSeeder.DependentTaskId));
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task RemoveDependency_Works()
    {
        var (ctx, conn, svc) = await SetupAsync();
        try
        {
            await svc.AddDependencyAsync(TestDataSeeder.DependentTaskId, TestDataSeeder.ParentTaskId);
            await svc.RemoveDependencyAsync(TestDataSeeder.DependentTaskId, TestDataSeeder.ParentTaskId);
            var prereqs = await svc.GetPrerequisitesAsync(TestDataSeeder.DependentTaskId);
            Assert.Empty(prereqs);
        }
        finally
        {
            ctx.Dispose();
            conn.Dispose();
            
        }
    }
}
