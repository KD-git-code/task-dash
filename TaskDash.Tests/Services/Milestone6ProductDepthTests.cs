using System.Diagnostics;
using TaskDash.Application.Services;
using TaskDash.Core.Plugins;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class Milestone6ProductDepthTests
{
    static Milestone6ProductDepthTests()
    {
        SQLitePCL.Batteries_V2.Init();
    }

    [Fact]
    public void QuickAddParser_ParsesFullSyntax()
    {
        var refDate = new DateTime(2026, 12, 14, 10, 0, 0); // Monday
        var res = QuickAddParser.Parse("Workout tomorrow 7am #fitness !high ~45m", refDate);

        Assert.Equal("Workout", res.Title);
        Assert.Equal(new DateTime(2026, 12, 15, 7, 0, 0), res.Deadline);
        Assert.Equal(Priority.High, res.Priority);
        Assert.Contains("fitness", res.HashTokens);
        Assert.Equal(45, res.EstimatedMinutes);
    }

    [Fact]
    public void QuickAddParser_PlainTitle_LeavesDeadlineNull()
    {
        var res = QuickAddParser.Parse("Fold clothes", new DateTime(2026, 12, 14));
        Assert.Equal("Fold clothes", res.Title);
        Assert.Null(res.Deadline);
        Assert.Equal(Priority.Normal, res.Priority);
        Assert.Empty(res.HashTokens);
        Assert.Null(res.EstimatedMinutes);
    }

    [Fact]
    public async Task IcsImportService_ImportsEventsAndSkipsMalformed()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        var tmpFile = Path.Combine(Path.GetTempPath(), $"taskdash-m6-{Guid.NewGuid():N}.ics");
        try
        {
            await File.WriteAllTextAsync(tmpFile, """
                BEGIN:VCALENDAR
                VERSION:2.0
                BEGIN:VEVENT
                SUMMARY:Team Standup
                DTSTART:20261215T093000
                RRULE:FREQ=DAILY
                DESCRIPTION:Daily sync
                END:VEVENT
                BEGIN:VTODO
                SUMMARY:Submit Tax Form
                DTSTART:20261220
                END:VTODO
                END:VCALENDAR
                """);

            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var ics = new IcsImportService(tasks);

            var preview = await ics.PreviewAsync(tmpFile);
            Assert.Equal(2, preview.EventCount);

            var imported = await ics.ImportAsync(tmpFile, categoryId: null);
            Assert.Equal(2, imported.ImportedCount);

            var all = (await tasks.GetActiveTasksAsync()).ToList();
            Assert.Contains(all, t => t.Title == "Team Standup" && t.Type == TaskType.Daily && t.CategoryId == null);
            Assert.Contains(all, t => t.Title == "Submit Tax Form" && t.Type == TaskType.OneTime && t.CategoryId == null);
        }
        finally
        {
            conn.Dispose();
            if (File.Exists(tmpFile)) File.Delete(tmpFile);
        }
    }

    [Fact]
    public async Task TemplateService_InstantiatesStarterPack()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var templates = new TemplateService(tasks);

            var packs = templates.GetAllPacks();
            Assert.True(packs.Count >= 3);

            var firstPack = packs[0];
            var created = await templates.InstantiatePackAsync(firstPack.Id, DateTime.Today);
            Assert.Equal(firstPack.Items.Count, created);
            Assert.Equal(firstPack.Items.Count, (await tasks.GetActiveTasksAsync()).Count());
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task GetRecurringStreaksAsync_ComputesPerTaskStreaksAndExcludesOneTimeTasks()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var today = DateTime.Today;
            await using (var db = factory.CreateDbContext())
            {
                var dailyTask = new TaskItem
                {
                    Id = Guid.NewGuid(),
                    Title = "Daily Habit",
                    Type = TaskType.Daily,
                    CreatedAt = today.AddDays(-10)
                };
                var oneTimeTask = new TaskItem
                {
                    Id = Guid.NewGuid(),
                    Title = "OneTime Task",
                    Type = TaskType.OneTime,
                    CreatedAt = today.AddDays(-5)
                };
                db.Tasks.AddRange(dailyTask, oneTimeTask);

                // Add 3 consecutive completed instances for dailyTask ending today
                for (int i = 2; i >= 0; i--)
                {
                    db.TaskInstances.Add(new TaskInstance
                    {
                        Id = Guid.NewGuid(),
                        TaskId = dailyTask.Id,
                        ScheduledDate = today.AddDays(-i),
                        Status = CompletionStatus.Completed,
                        CompletedAt = today.AddDays(-i).AddHours(9)
                    });
                }
                // Add an instance for oneTimeTask
                db.TaskInstances.Add(new TaskInstance
                {
                    Id = Guid.NewGuid(),
                    TaskId = oneTimeTask.Id,
                    ScheduledDate = today,
                    Status = CompletionStatus.Completed,
                    CompletedAt = today.AddHours(9)
                });

                await db.SaveChangesAsync();
            }

            var analytics = new AnalyticsService(factory);
            var streaks = await analytics.GetRecurringStreaksAsync();

            // 2. A OneTime task is NOT included in GetRecurringStreaksAsync()
            Assert.DoesNotContain(streaks, s => s.Title == "OneTime Task");

            // 1. A Daily task completed for the last 3 consecutive scheduled instances has CurrentStreak == 3 and BestStreak >= 3
            var dailyStreak = Assert.Single(streaks, s => s.Title == "Daily Habit");
            Assert.Equal(3, dailyStreak.CurrentStreak);
            Assert.True(dailyStreak.BestStreak >= 3);

            // 3. Results are ordered by CurrentStreak descending (if multiple, verified by structure, or check ordering generally)
            for (int i = 0; i < streaks.Count - 1; i++)
            {
                Assert.True(streaks[i].CurrentStreak >= streaks[i + 1].CurrentStreak);
            }
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task AnalyticsService_Insights_CalculatesStreakAndPeriodCompare()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var task = new TaskItem { Id = Guid.NewGuid(), Title = "Habit", Type = TaskType.Daily, CreatedAt = DateTime.Today.AddDays(-10) };
                db.Tasks.Add(task);
                for (int d = 0; d < 4; d++)
                {
                    db.TaskInstances.Add(new TaskInstance
                    {
                        Id = Guid.NewGuid(),
                        TaskId = task.Id,
                        ScheduledDate = DateTime.Today.AddDays(-d),
                        Status = CompletionStatus.Completed,
                        CompletedAt = DateTime.Today.AddDays(-d).AddHours(10)
                    });
                }
                await db.SaveChangesAsync();
            }

            var analytics = new AnalyticsService(factory);
            var insights = await analytics.GetInsightsAsync(30);

            Assert.Equal(4, insights.CurrentStreakDays);
            Assert.Equal(4, insights.BestStreakDays);
            Assert.Equal(4, insights.CurrentPeriodCompleted);
            Assert.NotEqual("—", insights.BusiestWeekdayName);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task CarryIncompleteDailyToToday_MarksEarlierWeekDailyAsSkipped()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var today = DateTime.Today;
            int diff = ((int)today.DayOfWeek + 6) % 7;
            if (diff == 0) return; // Monday has no earlier day in the current week

            var settings = new SettingsService(factory);
            var s = await settings.GetAsync();
            s.CarryIncompleteDailyToToday = true;
            await settings.SaveAsync(s);

            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var daily = await tasks.CreateTaskAsync(new TaskItem
            {
                Title = "Drink water",
                Type = TaskType.Daily,
                StartDate = today.AddDays(-1)
            });

            await tasks.EnsureInstancesAroundTodayAsync();
            var overdue = (await tasks.GetOverdueInstancesAsync()).ToList();
            Assert.DoesNotContain(overdue, i => i.TaskId == daily.Id);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public void PluginManifest_ChecksApiCompatibilityAndCapabilities()
    {
        var ok = new PluginManifest
        {
            Id = "sample.sync",
            MinApiVersion = "1.0.0",
            RequestedCapabilities = new List<string> { "ReadTasks", "Network" }
        };
        Assert.True(ok.IsApiCompatible());
        var caps = ok.ParseCapabilities();
        Assert.True(caps.HasFlag(PluginCapability.ReadTasks));
        Assert.True(caps.HasFlag(PluginCapability.Network));
        Assert.False(caps.HasFlag(PluginCapability.WriteTasks));

        var future = new PluginManifest { Id = "future.plugin", MinApiVersion = "9.0.0" };
        Assert.False(future.IsApiCompatible());
    }

    [Fact]
    public async Task Performance_LargeHistory_2000Tasks_10000Instances_StaysFastAndCleansUp()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var today = DateTime.Today;
            await using (var db = factory.CreateDbContext())
            {
                var taskList = new List<TaskItem>(2000);
                var instList = new List<TaskInstance>(10000);
                for (int i = 0; i < 2000; i++)
                {
                    var tid = Guid.NewGuid();
                    taskList.Add(new TaskItem
                    {
                        Id = tid,
                        Title = $"Task #{i}",
                        Type = TaskType.OneTime,
                        CreatedAt = today.AddDays(-(i % 60)),
                        Deadline = today.AddDays((i % 30) - 15)
                    });
                    for (int j = 0; j < 5; j++)
                    {
                        instList.Add(new TaskInstance
                        {
                            Id = Guid.NewGuid(),
                            TaskId = tid,
                            ScheduledDate = today.AddDays(-(j * 3) - (i % 10)),
                            Status = (i + j) % 2 == 0 ? CompletionStatus.Completed : CompletionStatus.Pending
                        });
                    }
                }
                db.Tasks.AddRange(taskList);
                db.TaskInstances.AddRange(instList);
                await db.SaveChangesAsync();
            }

            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);
            var analytics = new AnalyticsService(factory);

            var sw = Stopwatch.StartNew();
            var todayItems = (await tasks.GetInstancesForDateAsync(today)).ToList();
            var summary = await analytics.GetSummaryAsync(today.AddDays(-30), today);
            sw.Stop();

            Assert.True(summary.TasksScheduled > 0);
            Assert.True(sw.ElapsedMilliseconds < 2000, $"Large-history query took {sw.ElapsedMilliseconds}ms");
        }
        finally
        {
            // Yeet the in-memory SQLite dataset completely
            conn.Dispose();
        }
    }
}
