using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class OverdueAndDurationTests
{
    [Fact]
    public async Task FuturePending_IsNotMarkedOverdue()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var task = new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "Future",
                Type = TaskType.OneTime,
                Deadline = DateTime.Today.AddDays(3)
            };
            ctx.Tasks.Add(task);
            var inst = new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                ScheduledDate = DateTime.Today.AddDays(3),
                Status = CompletionStatus.Pending
            };
            ctx.TaskInstances.Add(inst);
            await ctx.SaveChangesAsync();

            var svc = new TaskService(factory, new RecurrenceEngine(factory));
            await svc.RefreshOverdueStatusesAsync();

            ctx.ChangeTracker.Clear();
            var reloaded = await ctx.TaskInstances.FindAsync(inst.Id);
            Assert.Equal(CompletionStatus.Pending, reloaded!.Status);
        }
        finally { conn.Dispose();  }
    }

    [Fact]
    public async Task PastPending_BecomesOverdue()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var task = new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "Past",
                Type = TaskType.OneTime,
                Deadline = DateTime.Today.AddDays(-2)
            };
            ctx.Tasks.Add(task);
            var inst = new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                ScheduledDate = DateTime.Today.AddDays(-2),
                Status = CompletionStatus.Pending
            };
            ctx.TaskInstances.Add(inst);
            await ctx.SaveChangesAsync();

            var svc = new TaskService(factory, new RecurrenceEngine(factory));
            await svc.RefreshOverdueStatusesAsync();

            ctx.ChangeTracker.Clear();
            var reloaded = await ctx.TaskInstances.FindAsync(inst.Id);
            Assert.Equal(CompletionStatus.Overdue, reloaded!.Status);
        }
        finally { conn.Dispose();  }
    }

    [Fact]
    public async Task CompletePastInstance_IsCompletedLate()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var task = new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "Late",
                Type = TaskType.OneTime,
                Deadline = DateTime.Today.AddDays(-1)
            };
            ctx.Tasks.Add(task);
            var inst = new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                ScheduledDate = DateTime.Today.AddDays(-1),
                Status = CompletionStatus.Overdue
            };
            ctx.TaskInstances.Add(inst);
            await ctx.SaveChangesAsync();

            var svc = new TaskService(factory, new RecurrenceEngine(factory));
            await svc.CompleteInstanceAsync(inst.Id);

            ctx.ChangeTracker.Clear();
            var reloaded = await ctx.TaskInstances.FindAsync(inst.Id);
            Assert.Equal(CompletionStatus.CompletedLate, reloaded!.Status);
            Assert.NotNull(reloaded.CompletedAt);
        }
        finally { conn.Dispose();  }
    }

    [Fact]
    public async Task SetActualMinutes_Persists()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var task = new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "Timed",
                Type = TaskType.OneTime,
                EstimatedMinutes = 60
            };
            ctx.Tasks.Add(task);
            var inst = new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                ScheduledDate = DateTime.Today,
                Status = CompletionStatus.Pending
            };
            ctx.TaskInstances.Add(inst);
            await ctx.SaveChangesAsync();

            var svc = new TaskService(factory, new RecurrenceEngine(factory));
            await svc.SetActualMinutesAsync(inst.Id, 45);

            ctx.ChangeTracker.Clear();
            var reloaded = await ctx.TaskInstances.FindAsync(inst.Id);
            Assert.Equal(45, reloaded!.ActualMinutes);
        }
        finally { conn.Dispose();  }
    }
}
