using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TaskDash.Infrastructure.Data;

public class TaskDashDbContextFactory : IDesignTimeDbContextFactory<TaskDashDbContext>
{
    public TaskDashDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TaskDashDbContext>();

        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash", "taskdash.db");

        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

        optionsBuilder.UseSqlite($"Data Source={dbPath}");

        return new TaskDashDbContext(optionsBuilder.Options);
    }
}
