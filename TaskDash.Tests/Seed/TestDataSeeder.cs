using Microsoft.EntityFrameworkCore;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Tests.Seed;

/// <summary>
/// Deterministic seed data for unit / integration tests.
/// Call SeedAsync after creating a fresh DbContext.
/// Categories are already seeded by DbContext.HasData — we reuse those GUIDs.
/// </summary>
public static class TestDataSeeder
{
    // Must match HasData GUIDs in TaskDashDbContext
    public static readonly Guid CatFitnessId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid CatAcademicsId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid CatProjectsId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid CatPersonalId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    public static readonly Guid DailyWorkoutId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    public static readonly Guid OneTimeAssignmentId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    public static readonly Guid WeeklyStudyId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    public static readonly Guid MonthlyBillId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    public static readonly Guid DependentTaskId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    public static readonly Guid ParentTaskId = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");

    public static readonly Guid TagUrgentId = Guid.Parse("a1000000-0000-0000-0000-000000000001");
    public static readonly Guid TagMLId = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    public static readonly Guid TagHealthId = Guid.Parse("a1000000-0000-0000-0000-000000000003");

    public static async Task SeedAsync(TaskDashDbContext db, DateTime? todayOverride = null)
    {
        var today = (todayOverride ?? DateTime.Today).Date;

        // Categories already exist via HasData — do NOT insert them again.

        // ---- Tags (only if missing) ----
        if (!await db.Tags.AnyAsync(t => t.Id == TagUrgentId))
        {
            db.Tags.AddRange(
                new Tag { Id = TagUrgentId, Name = "Urgent" },
                new Tag { Id = TagMLId, Name = "ML" },
                new Tag { Id = TagHealthId, Name = "Health" });
            await db.SaveChangesAsync();
        }

        // ---- 1. Daily recurring: Workout ----
        if (!await db.Tasks.AnyAsync(t => t.Id == DailyWorkoutId))
        {
            var workout = new TaskItem
            {
                Id = DailyWorkoutId,
                Title = "Workout",
                Type = TaskType.Daily,
                CategoryId = CatFitnessId,
                Priority = Priority.High,
                CreatedAt = today.AddDays(-20),
                StartDate = today.AddDays(-14),
                Notes = "30 min strength + cardio"
            };
            db.Tasks.Add(workout);

            for (int i = -14; i <= 7; i++)
            {
                var d = today.AddDays(i);
                var status = CompletionStatus.Pending;
                DateTime? completedAt = null;
                if (i < 0)
                {
                    if (i % 5 == 0) status = CompletionStatus.Skipped;
                    else if (i % 7 == 0) status = CompletionStatus.Overdue;
                    else
                    {
                        status = CompletionStatus.Completed;
                        completedAt = d.AddHours(7);
                    }
                }
                db.TaskInstances.Add(new TaskInstance
                {
                    Id = Guid.NewGuid(),
                    TaskId = DailyWorkoutId,
                    ScheduledDate = d,
                    Status = status,
                    CompletedAt = completedAt
                });
            }
        }

        // ---- 2. One-time assignment ----
        if (!await db.Tasks.AnyAsync(t => t.Id == OneTimeAssignmentId))
        {
            var assignment = new TaskItem
            {
                Id = OneTimeAssignmentId,
                Title = "Submit ML assignment",
                Type = TaskType.OneTime,
                CategoryId = CatAcademicsId,
                Priority = Priority.Critical,
                CreatedAt = today.AddDays(-5),
                Deadline = today.AddDays(2).AddHours(23).AddMinutes(59),
                Notes = "Chapter 4 exercises"
            };
            db.Tasks.Add(assignment);
            db.TaskInstances.Add(new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = OneTimeAssignmentId,
                ScheduledDate = assignment.Deadline.Value.Date,
                Status = CompletionStatus.Pending
            });
            db.TaskTags.Add(new TaskTag { TaskId = OneTimeAssignmentId, TagId = TagUrgentId });
            db.TaskTags.Add(new TaskTag { TaskId = OneTimeAssignmentId, TagId = TagMLId });
        }

        // ---- 3. Custom recurring: Study Mon/Wed/Fri ----
        if (!await db.Tasks.AnyAsync(t => t.Id == WeeklyStudyId))
        {
            var study = new TaskItem
            {
                Id = WeeklyStudyId,
                Title = "Study session",
                Type = TaskType.CustomRecurring,
                CategoryId = CatAcademicsId,
                Priority = Priority.Normal,
                CreatedAt = today.AddDays(-30),
                StartDate = today.AddDays(-21),
                Recurrence = new RecurrenceRule
                {
                    Id = Guid.NewGuid(),
                    TaskId = WeeklyStudyId,
                    Type = RecurrenceType.Weekly,
                    Interval = 1,
                    DaysOfWeek = "1,3,5" // Mon, Wed, Fri
                }
            };
            db.Tasks.Add(study);

            for (int i = -21; i <= 14; i++)
            {
                var d = today.AddDays(i);
                if (d.DayOfWeek is DayOfWeek.Monday or DayOfWeek.Wednesday or DayOfWeek.Friday)
                {
                    var status = i < 0
                        ? (i % 4 == 0 ? CompletionStatus.Skipped : CompletionStatus.Completed)
                        : CompletionStatus.Pending;
                    db.TaskInstances.Add(new TaskInstance
                    {
                        Id = Guid.NewGuid(),
                        TaskId = WeeklyStudyId,
                        ScheduledDate = d,
                        Status = status,
                        CompletedAt = status == CompletionStatus.Completed ? d.AddHours(18) : null
                    });
                }
            }
        }

        // ---- 4. Monthly: Pay bill on 1st ----
        if (!await db.Tasks.AnyAsync(t => t.Id == MonthlyBillId))
        {
            var bill = new TaskItem
            {
                Id = MonthlyBillId,
                Title = "Pay electricity bill",
                Type = TaskType.CustomRecurring,
                CategoryId = CatPersonalId,
                Priority = Priority.High,
                CreatedAt = today.AddMonths(-3),
                StartDate = new DateTime(today.Year, today.Month, 1).AddMonths(-2),
                Recurrence = new RecurrenceRule
                {
                    Id = Guid.NewGuid(),
                    TaskId = MonthlyBillId,
                    Type = RecurrenceType.Monthly,
                    Interval = 1,
                    DayOfMonth = 1,
                    MonthlyMode = MonthlyRecurrenceMode.DayOfMonth
                }
            };
            db.Tasks.Add(bill);

            for (int m = -2; m <= 1; m++)
            {
                var first = new DateTime(today.Year, today.Month, 1).AddMonths(m);
                var status = first.Date < today ? CompletionStatus.Completed : CompletionStatus.Pending;
                db.TaskInstances.Add(new TaskInstance
                {
                    Id = Guid.NewGuid(),
                    TaskId = MonthlyBillId,
                    ScheduledDate = first,
                    Status = status,
                    CompletedAt = status == CompletionStatus.Completed ? first.AddHours(10) : null
                });
            }
        }

        // ---- 5. Dependency pair ----
        if (!await db.Tasks.AnyAsync(t => t.Id == ParentTaskId))
        {
            var parent = new TaskItem
            {
                Id = ParentTaskId,
                Title = "Obtain dataset",
                Type = TaskType.OneTime,
                CategoryId = CatProjectsId,
                Priority = Priority.High,
                CreatedAt = today.AddDays(-10),
                Deadline = today.AddDays(-2),
            };
            db.Tasks.Add(parent);
            db.TaskInstances.Add(new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = ParentTaskId,
                ScheduledDate = parent.Deadline.Value.Date,
                Status = CompletionStatus.Completed,
                CompletedAt = today.AddDays(-3)
            });
        }

        if (!await db.Tasks.AnyAsync(t => t.Id == DependentTaskId))
        {
            var dependent = new TaskItem
            {
                Id = DependentTaskId,
                Title = "Clean dataset",
                Type = TaskType.OneTime,
                CategoryId = CatProjectsId,
                Priority = Priority.High,
                CreatedAt = today.AddDays(-8),
                Deadline = today.AddDays(5),
            };
            db.Tasks.Add(dependent);
            db.TaskInstances.Add(new TaskInstance
            {
                Id = Guid.NewGuid(),
                TaskId = DependentTaskId,
                ScheduledDate = dependent.Deadline.Value.Date,
                Status = CompletionStatus.Pending
            });
        }

        // ---- Reminders ----
        if (!await db.Reminders.AnyAsync(r => r.TaskId == OneTimeAssignmentId))
        {
            db.Reminders.Add(new Reminder
            {
                Id = Guid.NewGuid(),
                TaskId = OneTimeAssignmentId,
                OffsetBeforeDeadline = TimeSpan.FromHours(24),
                IsEnabled = true
            });
            db.Reminders.Add(new Reminder
            {
                Id = Guid.NewGuid(),
                TaskId = OneTimeAssignmentId,
                OffsetBeforeDeadline = TimeSpan.FromMinutes(30),
                IsEnabled = true
            });
        }

        await db.SaveChangesAsync();
    }

    public static async Task ClearAsync(TaskDashDbContext db)
    {
        db.TaskDependencies.RemoveRange(db.TaskDependencies);
        db.TaskTags.RemoveRange(db.TaskTags);
        db.Reminders.RemoveRange(db.Reminders);
        db.TaskInstances.RemoveRange(db.TaskInstances);
        db.RecurrenceRules.RemoveRange(db.RecurrenceRules);
        db.Tasks.RemoveRange(db.Tasks);
        db.Tags.RemoveRange(db.Tags);
        // Do not remove Categories — they come from HasData
        await db.SaveChangesAsync();
    }
}
