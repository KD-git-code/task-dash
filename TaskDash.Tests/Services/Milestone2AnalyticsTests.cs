using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class Milestone2AnalyticsTests
{
    [Fact]
    public async Task StatusDistribution_CountsByStatus()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var task = new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "A",
                Type = TaskType.OneTime,
                Priority = Priority.Normal,
                CreatedAt = DateTime.UtcNow
            };
            ctx.Tasks.Add(task);
            var today = DateTime.Today;
            ctx.TaskInstances.AddRange(
                new TaskInstance { Id = Guid.NewGuid(), TaskId = task.Id, ScheduledDate = today, Status = CompletionStatus.Completed },
                new TaskInstance { Id = Guid.NewGuid(), TaskId = task.Id, ScheduledDate = today.AddDays(-1), Status = CompletionStatus.Overdue },
                new TaskInstance { Id = Guid.NewGuid(), TaskId = task.Id, ScheduledDate = today.AddDays(-2), Status = CompletionStatus.Pending }
            );
            await ctx.SaveChangesAsync();

            var svc = new AnalyticsService(factory);
            var dist = await svc.GetStatusDistributionAsync(today.AddDays(-7), today);
            Assert.Equal(1, dist.Completed);
            Assert.Equal(1, dist.Overdue);
            Assert.Equal(1, dist.Pending);
            Assert.Equal(3, dist.Total);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task WeekdayProductivity_ReturnsSevenBuckets()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var task = new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "B",
                Type = TaskType.OneTime,
                Priority = Priority.Low,
                CreatedAt = DateTime.UtcNow
            };
            ctx.Tasks.Add(task);
            // Monday
            var monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
            ctx.TaskInstances.Add(new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                ScheduledDate = monday,
                Status = CompletionStatus.Completed
            });
            await ctx.SaveChangesAsync();

            var svc = new AnalyticsService(factory);
            var days = await svc.GetWeekdayProductivityAsync(monday, monday.AddDays(6));
            Assert.Equal(7, days.Count);
            Assert.Equal("Mon", days[0].WeekdayName);
            Assert.Equal("Sun", days[6].WeekdayName);
            Assert.True(days[0].AverageCompleted >= 1);
        }
        finally
        {
            conn.Dispose();
            
        }
    }
}
