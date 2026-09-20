using Microsoft.EntityFrameworkCore;
using TaskDash.Domain.Entities;
using Microsoft.EntityFrameworkCore.Design;

namespace TaskDash.Infrastructure.Data;

public class TaskDashDbContextFactory : IDesignTimeDbContextFactory<TaskDashDbContext>
{
    public TaskDashDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TaskDashDbContext>();

        // Use a temporary path just for migrations (the real path is set at runtime in App.xaml.cs)
        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash", "taskdash.db");

        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

        optionsBuilder.UseSqlite($"Data Source={dbPath}");

        return new TaskDashDbContext(optionsBuilder.Options);
    }
}

public class TaskDashDbContext : DbContext
{
    public TaskDashDbContext(DbContextOptions<TaskDashDbContext> options) : base(options) { }

    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<TaskInstance> TaskInstances => Set<TaskInstance>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<TaskTag> TaskTags => Set<TaskTag>();
    public DbSet<RecurrenceRule> RecurrenceRules => Set<RecurrenceRule>();
    public DbSet<Reminder> Reminders => Set<Reminder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TaskItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).IsRequired().HasMaxLength(500);
            e.HasOne(x => x.Category).WithMany(c => c.Tasks).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Recurrence).WithOne(r => r.Task).HasForeignKey<RecurrenceRule>(r => r.TaskId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskInstance>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Task).WithMany(t => t.Instances).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.TaskId, x.ScheduledDate }).IsUnique();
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
        });

        modelBuilder.Entity<Reminder>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Task).WithMany(t => t.Reminders).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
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
