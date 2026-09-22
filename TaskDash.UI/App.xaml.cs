using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Services;
using TaskDash.Infrastructure.Data;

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

        Services = services.BuildServiceProvider();

        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaskDashDbContext>();
            db.Database.EnsureCreated();
            TryAddReminderColumns(db);
        }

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
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Reminders ADD COLUMN LastTriggeredAt TEXT NULL"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Reminders ADD COLUMN SnoozeUntil TEXT NULL"); } catch { }
    }

    private async Task CheckRemindersAsync()
    {
        try
        {
            using var scope = Services.CreateScope();
            var monitor = scope.ServiceProvider.GetRequiredService<IReminderMonitor>();
            var due = await monitor.GetDueRemindersAsync();

            foreach (var item in due)
            {
                ShowToast(item.TaskTitle, item.Message);
                await monitor.MarkTriggeredAsync(item.ReminderId);
            }
        }
        catch
        {
            // Never crash the app on notification failures
        }
    }

    /// <summary>
    /// Lightweight in-app toast (bottom-right). Native Windows toasts need packaged
    /// identity / Windows SDK TFM and will be wired with system-tray stage later.
    /// </summary>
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

                var border = new Border
                {
                    Background = System.Windows.Media.Brushes.White,
                    BorderBrush = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(0x00, 0x78, 0xD4)),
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
            // Ignore notification UI failures
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _reminderTimer?.Stop();
        base.OnExit(e);
    }
}
