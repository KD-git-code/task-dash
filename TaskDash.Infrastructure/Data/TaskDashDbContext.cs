using Microsoft.EntityFrameworkCore;
using TaskDash.Domain.Entities;

namespace TaskDash.Infrastructure.Data;

public class TaskDashDbContext : DbContext
{
    public TaskDashDbContext(DbContextOptions<TaskDashDbContext> options) : base(options) { }

    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<TaskSubtask> TaskSubtasks => Set<TaskSubtask>();
    public DbSet<TaskInstance> TaskInstances => Set<TaskInstance>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<TaskTag> TaskTags => Set<TaskTag>();
    public DbSet<RecurrenceRule> RecurrenceRules => Set<RecurrenceRule>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<TaskDependency> TaskDependencies => Set<TaskDependency>();
    public DbSet<AppSettings> AppSettings => Set<AppSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TaskItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).IsRequired().HasMaxLength(500);
            e.Property(x => x.EstimatedMinutes);
            e.HasIndex(x => new { x.IsArchived, x.CreatedAt });
            e.HasOne(x => x.Category).WithMany(c => c.Tasks).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Recurrence).WithOne(r => r.Task).HasForeignKey<RecurrenceRule>(r => r.TaskId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskSubtask>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).IsRequired().HasMaxLength(240);
            e.HasOne(x => x.TaskItem)
                .WithMany(t => t.Subtasks)
                .HasForeignKey(x => x.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.TaskItemId, x.SortOrder });
        });

        modelBuilder.Entity<TaskInstance>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Task).WithMany(t => t.Instances).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.TaskId, x.ScheduledDate }).IsUnique();
            e.HasIndex(x => new { x.ScheduledDate, x.Status });
        });

        modelBuilder.Entity<Category>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(100);
        });

        modelBuilder.Entity<Tag>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(50);
        });

        modelBuilder.Entity<TaskTag>(e =>
        {
            e.HasKey(x => new { x.TaskId, x.TagId });
            e.HasOne(x => x.Task).WithMany(t => t.TaskTags).HasForeignKey(x => x.TaskId);
            e.HasOne(x => x.Tag).WithMany(t => t.TaskTags).HasForeignKey(x => x.TagId);
        });

        modelBuilder.Entity<RecurrenceRule>(e =>
        {
            e.HasKey(x => x.Id);
            // MonthlyMode and Weekday are simple columns; defaults handled by entity
        });

        modelBuilder.Entity<Reminder>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Task).WithMany(t => t.Reminders).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskDependency>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.DependentTask)
                .WithMany(t => t.Dependencies)
                .HasForeignKey(x => x.DependentTaskId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PrerequisiteTask)
                .WithMany(t => t.Dependents)
                .HasForeignKey(x => x.PrerequisiteTaskId)
                .OnDelete(DeleteBehavior.Restrict); // don't cascade-delete the prerequisite
            e.HasIndex(x => new { x.DependentTaskId, x.PrerequisiteTaskId }).IsUnique();
        });

        modelBuilder.Entity<AppSettings>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ThemeId).HasMaxLength(64);
            e.Property(x => x.CalendarExpandRecurring);
        });

        modelBuilder.Entity<AppSettings>().HasData(new AppSettings
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            NotificationsEnabled = true,
            QuietHoursEnabled = false,
            QuietHoursStartMinutes = 22 * 60,
            QuietHoursEndMinutes = 7 * 60,
            AutoBackupEnabled = true,
            AutoBackupRetainCount = 3,
            ThemeId = "midnight-indigo",
            CalendarExpandRecurring = false,
            UiDensity = "comfortable",
            UseMicaBackdrop = true,
            AnimationsEnabled = true,
            PageTransitionMs = 160,
            UiScalePercent = 100,
            ToastPosition = "bottom-right",
            LastView = "Today",
            WindowWidth = 1180,
            WindowHeight = 720,
            WindowLeft = 0,
            WindowTop = 0,
            WindowMaximized = false,
            RestoreHotkey = "Ctrl+Shift+T",
            CustomBackupFolder = null,
            EncryptDatabaseAtRest = false,
            CarryIncompleteDailyToToday = false,
            StartWithWindows = false,
            KeepRunningInTrayOnClose = true,
            HasCompletedOnboarding = false
        });

        // Seed default categories
        modelBuilder.Entity<Category>().HasData(
            new Category { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Name = "Fitness", SortOrder = 1 },
            new Category { Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), Name = "Academics", SortOrder = 2 },
            new Category { Id = Guid.Parse("33333333-3333-3333-3333-333333333333"), Name = "Projects", SortOrder = 3 },
            new Category { Id = Guid.Parse("44444444-4444-4444-4444-444444444444"), Name = "Personal", SortOrder = 4 },
            new Category { Id = Guid.Parse("55555555-5555-5555-5555-555555555555"), Name = "Administrative", SortOrder = 5 },
            new Category { Id = Guid.Parse("66666666-6666-6666-6666-666666666666"), Name = "Other", SortOrder = 6 }
        );
    }
}
