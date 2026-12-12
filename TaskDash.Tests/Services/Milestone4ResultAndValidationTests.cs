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
}
