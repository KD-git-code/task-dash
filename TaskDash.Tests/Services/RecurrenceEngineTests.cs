using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class RecurrenceEngineTests
{
    private static RecurrenceEngine CreateEngine()
    {
        // Engine only needs the DB for GenerateInstancesAsync; pure ShouldOccurOn tests don't hit DB.
        var (factory, _) = TestDbFactory.CreateSqliteFactory();
        return new RecurrenceEngine(factory);
    }

    // ---------- Daily ----------

    [Fact]
    public void Daily_OccursEveryDayFromStart()
    {
        var engine = CreateEngine();
        var task = new TaskItem
        {
            Type = TaskType.Daily,
            StartDate = new DateTime(2026, 9, 1),
            CreatedAt = new DateTime(2026, 9, 1)
        };

        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 1)));
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 15)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 8, 31)));
    }

    [Fact]
    public void Daily_WithInterval_EveryNDays()
    {
        var engine = CreateEngine();
        var task = new TaskItem
        {
            Type = TaskType.Daily,
            StartDate = new DateTime(2026, 9, 1),
            CreatedAt = new DateTime(2026, 9, 1),
            Recurrence = new RecurrenceRule
            {
                Type = RecurrenceType.Daily,
                Interval = 3
            }
        };

        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 1)));  // day 0
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 2)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 3)));
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 4)));  // day 3
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 7)));  // day 6
    }

    // ---------- Weekly ----------

    [Fact]
    public void Weekly_MonWedFri()
    {
        var engine = CreateEngine();
        // 2026-09-01 is a Tuesday
        var start = new DateTime(2026, 9, 1);
        var task = new TaskItem
        {
            Type = TaskType.CustomRecurring,
            StartDate = start,
            CreatedAt = start,
            Recurrence = new RecurrenceRule
            {
                Type = RecurrenceType.Weekly,
                Interval = 1,
                DaysOfWeek = "1,3,5" // Mon, Wed, Fri
            }
        };

        // Wed 2 Sep, Fri 4 Sep, Mon 7 Sep should occur
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 1))); // Tue
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 2)));  // Wed
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 3))); // Thu
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 4)));  // Fri
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 7)));  // Mon
    }

    [Fact]
    public void Weekly_EveryTwoWeeks()
    {
        var engine = CreateEngine();
        // Start on Monday 7 Sep 2026
        var start = new DateTime(2026, 9, 7);
        var task = new TaskItem
        {
            Type = TaskType.CustomRecurring,
            StartDate = start,
            CreatedAt = start,
            Recurrence = new RecurrenceRule
            {
                Type = RecurrenceType.Weekly,
                Interval = 2,
                DaysOfWeek = "1" // Monday only
            }
        };

        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 7)));   // week 0
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 14))); // week 1
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 21)));  // week 2
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 28))); // week 3
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 10, 5)));  // week 4
    }

    // ---------- Monthly DayOfMonth ----------

    [Fact]
    public void Monthly_DayOfMonth_1st()
    {
        var engine = CreateEngine();
        var start = new DateTime(2026, 1, 1);
        var task = new TaskItem
        {
            Type = TaskType.CustomRecurring,
            StartDate = start,
            CreatedAt = start,
            Recurrence = new RecurrenceRule
            {
                Type = RecurrenceType.Monthly,
                Interval = 1,
                MonthlyMode = MonthlyRecurrenceMode.DayOfMonth,
                DayOfMonth = 1
            }
        };

        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 1, 1)));
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 2, 1)));
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 3, 1)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 1, 2)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 2, 15)));
    }

    [Fact]
    public void Monthly_DayOfMonth_31_ClampsToLastDay()
    {
        // Feb 2026 has 28 days → should fire on 28 Feb
        Assert.True(RecurrenceEngine.IsDayOfMonthMatch(new DateTime(2026, 2, 28), 31));
        Assert.False(RecurrenceEngine.IsDayOfMonthMatch(new DateTime(2026, 2, 27), 31));
        Assert.True(RecurrenceEngine.IsDayOfMonthMatch(new DateTime(2026, 1, 31), 31));
        Assert.True(RecurrenceEngine.IsDayOfMonthMatch(new DateTime(2026, 4, 30), 31)); // April has 30
    }

    // ---------- Monthly LastWeekday ----------

    [Fact]
    public void Monthly_LastSunday()
    {
        var engine = CreateEngine();
        var start = new DateTime(2026, 9, 1);
        var task = new TaskItem
        {
            Type = TaskType.CustomRecurring,
            StartDate = start,
            CreatedAt = start,
            Recurrence = new RecurrenceRule
            {
                Type = RecurrenceType.Monthly,
                Interval = 1,
                MonthlyMode = MonthlyRecurrenceMode.LastWeekday,
                Weekday = 0 // Sunday
            }
        };

        // Last Sundays of Sep / Oct / Nov 2026
        // Sep 2026 last Sunday = 27 Sep
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 27)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 20)));
        // Oct 2026 last Sunday = 25 Oct
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 10, 25)));
        // Nov 2026 last Sunday = 29 Nov
        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 11, 29)));
    }

    [Theory]
    [InlineData(2026, 9, 27, 0, true)]  // last Sunday Sep
    [InlineData(2026, 9, 20, 0, false)] // not last
    [InlineData(2026, 2, 22, 0, true)]  // last Sunday Feb 2026
    [InlineData(2026, 5, 31, 0, true)]  // last Sunday May 2026
    public void IsLastWeekdayOfMonth_Works(int y, int m, int d, int weekday, bool expected)
    {
        Assert.Equal(expected, RecurrenceEngine.IsLastWeekdayOfMonth(new DateTime(y, m, d), weekday));
    }

    // ---------- EndDate ----------

    [Fact]
    public void EndDate_StopsOccurrence()
    {
        var engine = CreateEngine();
        var start = new DateTime(2026, 9, 1);
        var task = new TaskItem
        {
            Type = TaskType.CustomRecurring,
            StartDate = start,
            CreatedAt = start,
            Recurrence = new RecurrenceRule
            {
                Type = RecurrenceType.Daily,
                Interval = 1,
                EndDate = new DateTime(2026, 9, 5)
            }
        };

        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 5)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 6)));
    }

    // ---------- OneTime ----------

    [Fact]
    public void OneTime_OnlyOnDeadline()
    {
        var engine = CreateEngine();
        var task = new TaskItem
        {
            Type = TaskType.OneTime,
            Deadline = new DateTime(2026, 9, 23, 23, 59, 0),
            CreatedAt = new DateTime(2026, 9, 1)
        };

        Assert.True(engine.ShouldOccurOn(task, new DateTime(2026, 9, 23)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 22)));
        Assert.False(engine.ShouldOccurOn(task, new DateTime(2026, 9, 24)));
    }

    // ---------- Archived ----------

    [Fact]
    public void Archived_NeverOccurs()
    {
        var engine = CreateEngine();
        var task = new TaskItem
        {
            Type = TaskType.Daily,
            StartDate = new DateTime(2026, 1, 1),
            IsArchived = true
        };
        Assert.False(engine.ShouldOccurOn(task, DateTime.Today));
    }

    // ---------- GetNextOccurrence ----------

    [Fact]
    public void GetNextOccurrence_FindsNext()
    {
        var engine = CreateEngine();
        var start = new DateTime(2026, 9, 1); // Tuesday
        var task = new TaskItem
        {
            Type = TaskType.CustomRecurring,
            StartDate = start,
            CreatedAt = start,
            Recurrence = new RecurrenceRule
            {
                Type = RecurrenceType.Weekly,
                DaysOfWeek = "1,3,5"
            }
        };

        var next = engine.GetNextOccurrence(task, new DateTime(2026, 9, 3)); // Thursday
        Assert.Equal(new DateTime(2026, 9, 4), next); // Friday
    }

    // ---------- GenerateInstances (integration-ish) ----------

    [Fact]
    public async Task GenerateInstances_CreatesMissingOnly()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var engine = new RecurrenceEngine(factory);
            var task = new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "Test Daily",
                Type = TaskType.Daily,
                StartDate = DateTime.Today.AddDays(-3),
                CreatedAt = DateTime.Today.AddDays(-3)
            };
            ctx.Tasks.Add(task);
            await ctx.SaveChangesAsync();

            // Pre-create one instance
            ctx.TaskInstances.Add(new TaskInstance
            {
                TaskId = task.Id,
                ScheduledDate = DateTime.Today.AddDays(-1),
                Status = CompletionStatus.Completed
            });
            await ctx.SaveChangesAsync();

            await engine.GenerateInstancesAsync(task, DateTime.Today.AddDays(-3), DateTime.Today);

            var instances = ctx.TaskInstances.Where(i => i.TaskId == task.Id).ToList();
            // 4 days (-3,-2,-1,0) → 1 pre-existing + 3 new = 4
            Assert.Equal(4, instances.Count);
            // Pre-existing completed status must not be overwritten
            var existing = instances.Single(i => i.ScheduledDate.Date == DateTime.Today.AddDays(-1));
            Assert.Equal(CompletionStatus.Completed, existing.Status);
        }
        finally
        {
            conn.Dispose();
            
        }
    }
}
