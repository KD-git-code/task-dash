using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Services;
using TaskDash.Infrastructure.Data;
using TaskDash.UI.Services;
using TaskDash.UI.Themes;

namespace TaskDash.UI;

public partial class App : System.Windows.Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    private DispatcherTimer? _reminderTimer;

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
        services.AddScoped<IReminderMonitor, ReminderMonitor>();
        services.AddScoped<IPlanningService, PlanningService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IBackupService, BackupService>();

        Services = services.BuildServiceProvider();

        // Native toast activation (Complete / Snooze / Open) even when app is in background
        WindowsToastService.EnsureActivationHandler();

        // Automatic JSON backup (keeps latest N snapshots)
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(5000);
                using var scope = Services.CreateScope();
                var backup = scope.ServiceProvider.GetRequiredService<IBackupService>();
                await backup.RunAutoBackupIfDueAsync();
            }
            catch { }
        });

        string? preferredTheme = null;
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaskDashDbContext>();
            db.Database.EnsureCreated();
            TryAddReminderColumns(db);

            // Load preferred theme early so the first window paints correctly
            try
            {
                var settings = scope.ServiceProvider.GetRequiredService<ISettingsService>();
                var s = settings.GetAsync().GetAwaiter().GetResult();
                preferredTheme = s.ThemeId;
            }
            catch { }
        }

        ThemeManager.Initialize(preferredTheme);
            try
            {
                using var scope2 = Services.CreateScope();
                var settings2 = scope2.ServiceProvider.GetRequiredService<ISettingsService>();
                var s2 = settings2.GetAsync().GetAwaiter().GetResult();
                DensityManager.Apply(s2.UiDensity);
            }
            catch { DensityManager.Apply("comfortable"); }

        _reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _reminderTimer.Tick += async (_, _) => await CheckRemindersAsync();
        _reminderTimer.Start();

        Dispatcher.BeginInvoke(async () =>
        {
            await Task.Delay(3000);
            await CheckRemindersAsync();
        });
    }

    private static void TryAddReminderColumns(TaskDashDbContext db)
    {
        // Best-effort schema upgrades for existing installs (EnsureCreated does not alter)
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Reminders ADD COLUMN LastTriggeredAt TEXT NULL"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Reminders ADD COLUMN SnoozeUntil TEXT NULL"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE RecurrenceRules ADD COLUMN MonthlyMode INTEGER NOT NULL DEFAULT 0"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE RecurrenceRules ADD COLUMN Weekday INTEGER NULL"); } catch { }
        try
        {
            db.Database.ExecuteSqlRaw(@"
CREATE TABLE IF NOT EXISTS TaskDependencies (
    Id TEXT NOT NULL PRIMARY KEY,
    DependentTaskId TEXT NOT NULL,
    PrerequisiteTaskId TEXT NOT NULL,
    FOREIGN KEY (DependentTaskId) REFERENCES Tasks(Id) ON DELETE CASCADE,
    FOREIGN KEY (PrerequisiteTaskId) REFERENCES Tasks(Id) ON DELETE RESTRICT
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_TaskDependencies_Dependent_Prerequisite
    ON TaskDependencies (DependentTaskId, PrerequisiteTaskId);");
        }
        catch { }
    
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Tasks ADD COLUMN EstimatedMinutes INTEGER NULL"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE TaskInstances ADD COLUMN ActualMinutes INTEGER NULL"); } catch { }
        try
        {
            db.Database.ExecuteSqlRaw(@"
CREATE TABLE IF NOT EXISTS AppSettings (
    Id TEXT NOT NULL PRIMARY KEY,
    NotificationsEnabled INTEGER NOT NULL DEFAULT 1,
    QuietHoursEnabled INTEGER NOT NULL DEFAULT 0,
    QuietHoursStartMinutes INTEGER NOT NULL DEFAULT 1320,
    QuietHoursEndMinutes INTEGER NOT NULL DEFAULT 420,
    AutoBackupEnabled INTEGER NOT NULL DEFAULT 1,
    AutoBackupRetainCount INTEGER NOT NULL DEFAULT 3,
    LastAutoBackupAt TEXT NULL
);");
        }
        catch { }
        try
        {
            db.Database.ExecuteSqlRaw(
                "INSERT OR IGNORE INTO AppSettings (Id, NotificationsEnabled, QuietHoursEnabled, QuietHoursStartMinutes, QuietHoursEndMinutes, AutoBackupEnabled, AutoBackupRetainCount) VALUES ('00000000-0000-0000-0000-000000000001', 1, 0, 1320, 420, 1, 3)");
        }
        catch { }

        // Theme support (added after initial schema)
        try { db.Database.ExecuteSqlRaw("ALTER TABLE AppSettings ADD COLUMN ThemeId TEXT NOT NULL DEFAULT 'midnight-indigo'"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE AppSettings ADD COLUMN CalendarExpandRecurring INTEGER NOT NULL DEFAULT 0"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE AppSettings ADD COLUMN UiDensity TEXT NOT NULL DEFAULT 'comfortable'"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE AppSettings ADD COLUMN UseMicaBackdrop INTEGER NOT NULL DEFAULT 1"); } catch { }
    }
    private async Task CheckRemindersAsync()
    {
        try
        {
            using var scope = Services.CreateScope();
            var settings = scope.ServiceProvider.GetRequiredService<ISettingsService>();
            if (await settings.AreNotificationsSuppressedAsync())
                return;

            var monitor = scope.ServiceProvider.GetRequiredService<IReminderMonitor>();
            var due = await monitor.GetDueRemindersAsync();

            foreach (var item in due)
            {
                WindowsToastService.ShowReminderToast(
                    item.ReminderId,
                    item.TaskId,
                    item.InstanceId,
                    item.TaskTitle,
                    item.Message);
                await monitor.MarkTriggeredAsync(item.ReminderId);
            }
        }
        catch
        {
        }
    }

    public static void ShowToast(string title, string body)
    {
        try
        {
            Current.Dispatcher.Invoke(() =>
            {
                var text = new TextBlock
                {
                    Text = $"{title}\n{body}",
                    Margin = new Thickness(14),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 13
                };

                var surfaceBrush = Current.Resources["Theme.Surface"] as System.Windows.Media.Brush
                                   ?? System.Windows.Media.Brushes.White;
                var accentBrush = Current.Resources["Theme.Accent"] as System.Windows.Media.Brush
                                  ?? new System.Windows.Media.SolidColorBrush(
                                      System.Windows.Media.Color.FromRgb(0xF4, 0x3F, 0x5E));
                var textBrush = Current.Resources["Theme.TextPrimary"] as System.Windows.Media.Brush;
                if (textBrush != null) text.Foreground = textBrush;

                var border = new Border
                {
                    Background = surfaceBrush,
                    BorderBrush = accentBrush,
                    BorderThickness = new Thickness(0, 0, 0, 3),
                    Child = text,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        BlurRadius = 12,
                        Opacity = 0.35,
                        ShadowDepth = 2
                    }
                };

                var w = new Window
                {
                    Title = "TaskDash",
                    Content = border,
                    Width = 340,
                    SizeToContent = SizeToContent.Height,
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = System.Windows.Media.Brushes.Transparent,
                    ResizeMode = ResizeMode.NoResize,
                    Topmost = true,
                    ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual
                };

                var workArea = SystemParameters.WorkArea;
                w.Left = workArea.Right - 352;
                w.Top = workArea.Bottom - 140;
                w.Show();

                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
                t.Tick += (_, _) =>
                {
                    t.Stop();
                    try { w.Close(); } catch { }
                };
                t.Start();
            });
        }
        catch
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _reminderTimer?.Stop();
        base.OnExit(e);
    }
}
