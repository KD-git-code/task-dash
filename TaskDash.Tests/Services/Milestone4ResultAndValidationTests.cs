using TaskDash.Application.Common;
using TaskDash.Application.Models;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class Milestone4ResultAndValidationTests
{
    [Fact]
    public void Result_Ok_Succeeded()
    {
        var r = Result.Ok();
        Assert.True(r.Succeeded);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Result_Fail_HasErrors()
    {
        var r = Result.Fail(new[] { "a", "b" });
        Assert.False(r.Succeeded);
        Assert.Equal("a", r.Error);
        Assert.Equal(2, r.Errors.Count);
    }

    [Fact]
    public void ResultT_Ok_CarriesValue()
    {
        var r = Result<int>.Ok(42);
        Assert.True(r.Succeeded);
        Assert.Equal(42, r.Value);
    }

    [Fact]
    public void Validate_EmptyTitle_Fails()
    {
        var r = TaskWriteValidator.Validate(new TaskWriteRequest { Title = "  " });
        Assert.False(r.Succeeded);
        Assert.Contains(r.Errors, e => e.Contains("Title", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validate_ValidOneTime_Ok()
    {
        var r = TaskWriteValidator.Validate(new TaskWriteRequest
        {
            Title = "Ship M4",
            Type = TaskType.OneTime,
            Priority = Priority.High,
            Deadline = DateTime.Today.AddDays(1)
        });
        Assert.True(r.Succeeded);
    }

    [Fact]
    public void Validate_SelfDependency_Fails()
    {
        var id = Guid.NewGuid();
        var r = TaskWriteValidator.Validate(new TaskWriteRequest
        {
            Id = id,
            Title = "Loop",
            DependsOnTaskId = id
        });
        Assert.False(r.Succeeded);
    }

    [Fact]
    public async Task SettingsService_WithFactory_RoundTrips()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            s.PageTransitionMs = 220;
            s.AnimationsEnabled = false;
            await svc.SaveAsync(s);

            var loaded = await svc.GetAsync();
            Assert.Equal(220, loaded.PageTransitionMs);
            Assert.False(loaded.AnimationsEnabled);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task TaskService_WithFactory_CreatesTask()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var created = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Factory task",
                Type = TaskType.OneTime,
                Deadline = DateTime.Today
            });
            Assert.NotEqual(Guid.Empty, created.Id);

            var found = await tasks.GetTaskByIdAsync(created.Id);
            Assert.NotNull(found);
            Assert.Equal("Factory task", found!.Title);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public void Validate_WeeklyRecurrenceWithoutDays_Fails()
    {
        var r = TaskWriteValidator.Validate(new TaskWriteRequest
        {
            Title = "Weekly standup",
            Type = TaskType.CustomRecurring,
            RecurrenceType = RecurrenceType.Weekly,
            DaysOfWeek = ""
        });
        Assert.False(r.Succeeded);
        Assert.Contains(r.Errors, e => e.Contains("weekday", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SearchTasks_BlankQuery_IncludeArchived_ReturnsArchived()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var active = await tasks.CreateTaskAsync(new TaskItem { Title = "Active one", Type = TaskType.OneTime });
            var archived = await tasks.CreateTaskAsync(new TaskItem { Title = "Archived one", Type = TaskType.OneTime });
            await tasks.ArchiveTaskAsync(archived.Id);

            var activeOnly = (await tasks.SearchTasksAsync("", includeArchived: false)).ToList();
            var withArchived = (await tasks.SearchTasksAsync("", includeArchived: true)).ToList();

            Assert.Single(activeOnly, t => t.Id == active.Id);
            Assert.Equal(2, withArchived.Count);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task CreateFromWriteAsync_PersistsReminder()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var res = await tasks.CreateFromWriteAsync(new TaskWriteRequest
            {
                Title = "Doctor visit",
                Type = TaskType.OneTime,
                Deadline = DateTime.Today.AddHours(15),
                ReminderEnabled = true,
                ReminderOffsetMinutes = 30
            });

            Assert.True(res.Succeeded);
            var loaded = await tasks.GetTaskByIdAsync(res.Value!.Id);
            Assert.NotNull(loaded);
            Assert.Single(loaded!.Reminders);
            Assert.Equal(TimeSpan.FromMinutes(30), loaded.Reminders.First().OffsetBeforeDeadline);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task RescheduleTaskAsync_MovesOneTimeTaskAndInstance()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var created = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Reschedule me",
                Type = TaskType.OneTime,
                Deadline = DateTime.Today.AddDays(1)
            });

            var newDate = DateTime.Today.AddDays(5);
            await tasks.RescheduleTaskAsync(created.Id, null, newDate);

            var updated = await tasks.GetTaskByIdAsync(created.Id);
            Assert.NotNull(updated);
            Assert.Equal(newDate.Date, updated!.StartDate?.Date);
            Assert.Contains(updated.Instances, i => i.ScheduledDate.Date == newDate.Date);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task UpdateTaskNotesAsync_PersistsNotes()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var created = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Notes task",
                Type = TaskType.OneTime
            });

            await tasks.UpdateTaskNotesAsync(created.Id, "  Hello world notes  ");

            var updated = await tasks.GetTaskByIdAsync(created.Id);
            Assert.NotNull(updated);
            Assert.Equal("Hello world notes", updated!.Notes);
        }
        finally
        {
            conn.Dispose();
        }
    }
}
