using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class V110FeaturesTests
{
    static V110FeaturesTests()
    {
        SQLitePCL.Batteries_V2.Init();
    }

    [Fact]
    public async Task Subtasks_AddToggleAndDelete_WorksEndToEnd()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);

            var task = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Parent Task",
                Type = TaskType.OneTime
            });

            var sub1 = await tasks.AddSubtaskAsync(task.Id, "Subtask 1");
            var sub2 = await tasks.AddSubtaskAsync(task.Id, "Subtask 2");

            await tasks.ToggleSubtaskAsync(sub1.Id);

            var subtasks = await tasks.GetSubtasksAsync(task.Id);
            Assert.Equal(2, subtasks.Count);
            Assert.Equal(1, subtasks.Count(s => s.IsCompleted));

            await tasks.DeleteSubtaskAsync(sub2.Id);

            var remaining = await tasks.GetSubtasksAsync(task.Id);
            Assert.Single(remaining);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task GetDependentsAsync_ReturnsTasksUnblockedByPrerequisite()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);

            var taskA = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Task A",
                Type = TaskType.OneTime
            });

            var taskB = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Task B",
                Type = TaskType.OneTime
            });

            await tasks.AddDependencyAsync(taskB.Id, taskA.Id);

            var dependents = await tasks.GetDependentsAsync(taskA.Id);
            Assert.Single(dependents);
            Assert.Contains(dependents, d => d.Id == taskB.Id);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task RescheduleToLaterDate_IncrementsDeferredCount()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);

            var today = DateTime.Today;
            var task = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Scheduled Task",
                Type = TaskType.OneTime,
                StartDate = today,
                Deadline = today
            });

            await tasks.RescheduleTaskAsync(task.Id, null, today.AddDays(3));

            var fetched = await tasks.GetTaskByIdAsync(task.Id);
            Assert.NotNull(fetched);
            Assert.Equal(1, fetched.DeferredCount);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task GetInsightsAsync_ComputesFocusTimeAndEstimationBias()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var analytics = new AnalyticsService(factory);

            var today = DateTime.Today;
            var task = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Focused Task",
                Type = TaskType.OneTime,
                EstimatedMinutes = 30
            });

            await using (var db = factory.CreateDbContext())
            {
                var instance = db.TaskInstances.FirstOrDefault(i => i.TaskId == task.Id);
                if (instance != null)
                {
                    instance.ActualMinutes = 45;
                    instance.Status = CompletionStatus.Completed;
                    await db.SaveChangesAsync();
                }
            }

            var insights = await analytics.GetInsightsAsync(30);
            Assert.Equal(45, insights.TotalFocusMinutes);
            Assert.Equal(1, insights.FocusSessionCount);
            Assert.Equal(50.0, insights.EstimationBiasPercent);
        }
        finally
        {
            conn.Dispose();
        }
    }
}
