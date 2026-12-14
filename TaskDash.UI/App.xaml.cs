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
using TaskDash.Infrastructure.Security;
using TaskDash.UI.Commands;
using TaskDash.UI.Motion;
using TaskDash.UI.Navigation;
using TaskDash.UI.Services;
using TaskDash.UI.Themes;
using TaskDash.UI.Toasts;
using TaskDash.UI.Windows;

namespace TaskDash.UI;

public partial class App : System.Windows.Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static string AppDataDirectory { get; private set; } = "";
    public static string DatabasePath { get; private set; } = "";
    public static bool StartMinimizedToTray { get; private set; }
    private BackgroundWorkHost? _background;
    private SingleInstanceGuard? _singleInstance;
    private PluginHost? _plugins;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        StartMinimizedToTray = e.Args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));

        // Initialize SQLCipher provider before any SQLite connection opens
        SQLitePCL.Batteries_V2.Init();

        // Single-instance check: signal primary instance to restore, else show friendly dialog
        _singleInstance = new SingleInstanceGuard();
        if (!_singleInstance.TryAcquire())
        {
            if (!SingleInstanceGuard.TrySignalPrimaryToRestore())
            {
                ThemeManager.Initialize(null);
                ConfirmDialog.Ask(
                    null,
                    "TaskDash is already running",
                    "Another instance of TaskDash is already open.",
                    "Check the system tray or press Ctrl+Shift+T to bring it to the front.",
                    confirmLabel: "OK",
                    cancelLabel: "");
            }
            Shutdown();
            return;
        }

        _singleInstance.StartActivationListener(() =>
        {
            Dispatcher.Invoke(() =>
            {
                if (MainWindow is MainWindow mw)
                    mw.ShowFromTray();
            });
        });

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash");
        Directory.CreateDirectory(appData);
        var dbPath = Path.Combine(appData, "taskdash.db");
        AppDataDirectory = appData;
        DatabasePath = dbPath;
        var logDir = Path.Combine(appData, "logs");
        Directory.CreateDirectory(logDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(logDir, "taskdash-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Unhandled UI dispatcher exception");
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                Log.Fatal(ex, "Unhandled AppDomain exception");
        };

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddSerilog(Log.Logger, dispose: false));

        services.AddSingleton<IDbContextFactory<TaskDashDbContext>>(
            new DynamicSqliteDbContextFactory(dbPath, appData));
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
        services.AddTransient<IIcsImportService, IcsImportService>();
        services.AddTransient<ITemplateService, TemplateService>();
        services.AddSingleton<IMotionService, MotionService>();
        services.AddSingleton<IToastService, ToastService>();
        services.AddSingleton<CommandPaletteService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<FocusTimerService>();
        services.AddSingleton<PluginHost>();
        services.AddSingleton<BackgroundWorkHost>();

        Services = services.BuildServiceProvider();
        var log = Services.GetRequiredService<ILoggerFactory>().CreateLogger("TaskDash.App");

        WindowsToastService.EnsureActivationHandler();

        Domain.Entities.AppSettings? startupSettings = null;
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IDbContextFactory<TaskDashDbContext>>().CreateDbContext();
            try
            {
                // 1. Pre-migration snapshot whenever pending EF migrations exist on an existing DB
                if (File.Exists(dbPath))
                {
                    try
                    {
                        var pending = db.Database.GetPendingMigrations().ToList();
                        if (pending.Count > 0)
                        {
                            SqliteSchemaGuard.CheckpointWalAsync(db, log).GetAwaiter().GetResult();
                            SqliteSchemaGuard.BackupBeforeMigration(dbPath, log);
                        }
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning(ex, "Could not inspect pending migrations before snapshot");
                    }
                }

                // 2. Apply EF migrations
                try
                {
                    db.Database.Migrate();
                    log.LogInformation("Database migrated");
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Migrate failed — will attempt schema verification");
                }

                // 3. Ensure schema & enable WAL + run PRAGMA quick_check integrity check
                var schemaOk = SqliteSchemaGuard
                    .EnsureCurrentSchemaAsync(db, log)
                    .GetAwaiter()
                    .GetResult();
                var integrityOk = schemaOk && SqliteSchemaGuard
                    .CheckIntegrityAsync(db, log)
                    .GetAwaiter()
                    .GetResult();

                if (integrityOk)
                {
                    SqliteSchemaGuard.EnableWalModeAsync(db, log).GetAwaiter().GetResult();
                }
                else
                {
                    log.LogError("Database integrity or schema check failed — initiating guided recovery");
                    ThemeManager.Initialize(null);
                    var backupSvc = scope.ServiceProvider.GetRequiredService<IBackupService>();
                    var latestAuto = backupSvc.ListAutomaticBackups().FirstOrDefault();

                    var prompt = latestAuto != null
                        ? "The local database failed its startup integrity check. Your existing file will be backed up first.\n\nWould you like to recreate the database and restore from your latest automatic JSON backup?"
                        : "The local database failed its startup integrity check. Your existing file will be backed up first.\n\nRecreate a fresh database to continue?";

                    var recover = ConfirmDialog.Ask(
                        null,
                        "Database Recovery",
                        prompt,
                        latestAuto != null ? $"Latest backup: {Path.GetFileName(latestAuto)}" : null,
                        confirmLabel: latestAuto != null ? "Recover & Restore" : "Recreate Fresh",
                        isDestructive: true);

                    if (recover)
                    {
                        db.Dispose();
                        SqliteSchemaGuard.TryBackupDatabaseFile(dbPath, log);
                        db = scope.ServiceProvider
                            .GetRequiredService<IDbContextFactory<TaskDashDbContext>>()
                            .CreateDbContext();
                        db.Database.EnsureDeleted();
                        db.Database.Migrate();
                        SqliteSchemaGuard.EnsureCurrentSchemaAsync(db, log).GetAwaiter().GetResult();
                        SqliteSchemaGuard.EnableWalModeAsync(db, log).GetAwaiter().GetResult();

                        if (latestAuto != null)
                        {
                            try
                            {
                                var restored = backupSvc.ImportJsonAsync(latestAuto, merge: true).GetAwaiter().GetResult();
                                log.LogInformation("Recovered database from backup: {Msg}", restored.Message);
                            }
                            catch (Exception rex)
                            {
                                log.LogError(rex, "Auto-restore from JSON backup failed during recovery");
                            }
                        }
                    }
                }
            }
            finally
            {
                try { db.Dispose(); } catch { }
            }

            try
            {
                var settings = scope.ServiceProvider.GetRequiredService<ISettingsService>();
                startupSettings = settings.GetAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Failed to load settings at startup");
            }
        }

        ThemeManager.Initialize(startupSettings?.ThemeId);
        DensityManager.Apply(startupSettings?.UiDensity ?? DensityManager.Comfortable);
        UiScale.Apply(startupSettings?.UiScalePercent ?? 100);
        Services.GetRequiredService<IMotionService>().Enabled = startupSettings?.AnimationsEnabled ?? true;

        _plugins = Services.GetRequiredService<PluginHost>();
        _ = _plugins.DiscoverAndLoadEnabledAsync();

        _background = Services.GetRequiredService<BackgroundWorkHost>();
        _background.Start();
    }

    public static void ShowToast(string title, string body)
    {
        try
        {
            var toastSvc = Services?.GetService<IToastService>();
            if (toastSvc != null && Current?.MainWindow is { IsVisible: true })
            {
                toastSvc.Info(string.IsNullOrWhiteSpace(body) ? title : $"{title}: {body}");
                return;
            }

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
        try { _plugins?.Dispose(); } catch { }
        try { _background?.Dispose(); } catch { }
        try { _singleInstance?.Dispose(); } catch { }
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
