using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Services;
using TaskDash.Infrastructure.Data;

namespace TaskDash.UI;

public partial class App : System.Windows.Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();

        var dbPath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash", "taskdash.db");

        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dbPath)!);

        services.AddDbContext<TaskDashDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));

        services.AddScoped<IRecurrenceEngine, RecurrenceEngine>();
        services.AddScoped<ITaskService, TaskService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IExportService, ExportService>();

        Services = services.BuildServiceProvider();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaskDashDbContext>();
        db.Database.EnsureCreated();
    }
}
