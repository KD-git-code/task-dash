using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Services;
using TaskDash.Infrastructure.Data;
using TaskDash.UI.Commands;
using TaskDash.UI.Motion;
using TaskDash.UI.Navigation;
using TaskDash.UI.Services;
using TaskDash.UI.Themes;
using TaskDash.UI.Toasts;

namespace TaskDash.UI;

public partial class App : System.Windows.Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    private BackgroundWorkHost? _background;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash");
        Directory.CreateDirectory(appData);
        var dbPath = Path.Combine(appData, "taskdash.db");
        var logDir = Path.Combine(appData, "logs");
        Directory.CreateDirectory(logDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(logDir, "taskdash-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddSerilog(Log.Logger, dispose: false));

        services.AddDbContextFactory<TaskDashDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));
        // Optional scoped context for code that still resolves TaskDashDbContext directly
        services.AddScoped(sp =>
            sp.GetRequiredService<IDbContextFactory<TaskDashDbContext>>().CreateDbContext());

        // Transient: services own short-lived contexts via IDbContextFactory; UI resolves from root provider.
        services.AddTransient<IRecurrenceEngine, RecurrenceEngine>();
        services.AddTransient<ITaskService, TaskService>();
        services.AddTransient<IAnalyticsService, AnalyticsService>();
        services.AddTransient<IExportService, ExportService>();
        services.AddTransient<IReminderMonitor, ReminderMonitor>();
        services.AddTransient<IPlanningService, PlanningService>();
        services.AddTransient<ISettingsService, SettingsService>();
        services.AddTransient<IBackupService, BackupService>();
        services.AddSingleton<IMotionService, MotionService>();
        services.AddSingleton<IToastService, ToastService>();
        services.AddSingleton<CommandPaletteService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<BackgroundWorkHost>();

        Services = services.BuildServiceProvider();
        var log = Services.GetRequiredService<ILoggerFactory>().CreateLogger("TaskDash.App");

        WindowsToastService.EnsureActivationHandler();

        string? preferredTheme = null;
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IDbContextFactory<TaskDashDbContext>>().CreateDbContext();
            try
            {
                try
                {
                    db.Database.Migrate();
                    log.LogInformation("Database migrated");
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Migrate failed — will attempt schema repair / recreate");
                }

                // Migrate can succeed (or no-op) while the physical schema is still incomplete
                // when __EFMigrationsHistory is ahead of the real tables (common after ad-hoc
                // ALTERs or a partially applied M4 migration). Repair additively first.
                var schemaOk = SqliteSchemaGuard
                    .EnsureCurrentSchemaAsync(db, log)
                    .GetAwaiter()
                    .GetResult();

                if (!schemaOk)
                {
                    log.LogWarning("Schema repair failed — backing up and recreating database");
                    try
                    {
                        db.Dispose();
                        SqliteSchemaGuard.TryBackupDatabaseFile(dbPath, log);
                        // New context after dispose; factory still points at same path
                        db = scope.ServiceProvider
                            .GetRequiredService<IDbContextFactory<TaskDashDbContext>>()
                            .CreateDbContext();
                        db.Database.EnsureDeleted();
                        db.Database.Migrate();
                        schemaOk = SqliteSchemaGuard
                            .EnsureCurrentSchemaAsync(db, log)
                            .GetAwaiter()
                            .GetResult();
                        if (!schemaOk)
                            log.LogError("Database recreate left schema invalid");
                    }
                    catch (Exception ex2)
                    {
                        log.LogError(ex2, "Database recreate failed");
                    }
                }
            }
            finally
            {
                try { db.Dispose(); } catch { /* already disposed on recreate path */ }
            }

            try
            {
                var settings = scope.ServiceProvider.GetRequiredService<ISettingsService>();
                var s = settings.GetAsync().GetAwaiter().GetResult();
                preferredTheme = s.ThemeId;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Failed to load settings at startup");
            }
        }

        ThemeManager.Initialize(preferredTheme);
        try
        {
            using var scope2 = Services.CreateScope();
            var settings2 = scope2.ServiceProvider.GetRequiredService<ISettingsService>();
            var s2 = settings2.GetAsync().GetAwaiter().GetResult();
            DensityManager.Apply(s2.UiDensity);
            UiScale.Apply(s2.UiScalePercent);
            var motion = Services.GetRequiredService<IMotionService>();
            motion.Enabled = s2.AnimationsEnabled;
        }
        catch
        {
            DensityManager.Apply("comfortable");
            UiScale.Apply(100);
        }

        _background = Services.GetRequiredService<BackgroundWorkHost>();
        _background.Start();
    }

    public static void ShowToast(string title, string body)
    {
        try
        {
            var app = System.Windows.Application.Current;
            if (app == null) return;
            app.Dispatcher.Invoke(() =>
            {
                var text = new TextBlock
                {
                    Text = $"{title}\n{body}",
                    Margin = new Thickness(14),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 13
                };

                var surfaceBrush = app.Resources["Theme.Surface"] as System.Windows.Media.Brush
                                   ?? System.Windows.Media.Brushes.White;
                var accentBrush = app.Resources["Theme.Accent"] as System.Windows.Media.Brush
                                  ?? new System.Windows.Media.SolidColorBrush(
                                      System.Windows.Media.Color.FromRgb(0xF4, 0x3F, 0x5E));
                var textBrush = app.Resources["Theme.TextPrimary"] as System.Windows.Media.Brush;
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
        try { _background?.Dispose(); } catch { }
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
