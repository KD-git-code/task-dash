using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Services;

/// <summary>
/// Owns reminder polling, auto-backup, and light maintenance.
/// Runs on a cancellable PeriodicTimer off the UI thread; uses DI scopes per cycle.
/// </summary>
public sealed class BackgroundWorkHost : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly ILogger<BackgroundWorkHost> _log;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loopTask;
    private int _tick;

    public BackgroundWorkHost(IServiceProvider services, ILogger<BackgroundWorkHost> log)
    {
        _services = services;
        _log = log;
    }

    public void Start()
    {
        if (_loopTask != null) return;
        _log.LogInformation("BackgroundWorkHost started");
        _loopTask = Task.Run(() => RunLoopAsync(_cts.Token), _cts.Token);
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), ct);
            await RunBackupCycleAsync();
            await RunReminderCycleAsync();

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
            while (await timer.WaitForNextTickAsync(ct))
            {
                _tick++;
                await RunReminderCycleAsync();
                if (_tick % 10 == 0)
                    await RunBackupCycleAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Background loop terminated unexpectedly");
        }
    }

    private async Task RunReminderCycleAsync()
    {
        try
        {
            using var scope = _services.CreateScope();
            var settings = scope.ServiceProvider.GetRequiredService<ISettingsService>();
            if (await settings.AreNotificationsSuppressedAsync())
                return;

            var monitor = scope.ServiceProvider.GetRequiredService<IReminderMonitor>();
            var due = await monitor.GetDueRemindersAsync();
            var toasts = scope.ServiceProvider.GetService<IToastService>();

            foreach (var item in due)
            {
                _log.LogInformation("Reminder due for task {TaskId}", item.TaskId);
                WindowsToastService.ShowReminderToast(
                    item.ReminderId,
                    item.TaskId,
                    item.InstanceId,
                    item.TaskTitle,
                    item.Message);
                toasts?.Info(string.IsNullOrWhiteSpace(item.Message)
                    ? $"Reminder: {item.TaskTitle}"
                    : item.Message);
                await monitor.MarkTriggeredAsync(item.ReminderId);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Reminder cycle failed");
        }
    }

    private async Task RunBackupCycleAsync()
    {
        try
        {
            using var scope = _services.CreateScope();
            var backup = scope.ServiceProvider.GetRequiredService<IBackupService>();
            var path = await backup.RunAutoBackupIfDueAsync();
            if (path != null)
                _log.LogInformation("Auto-backup completed");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Auto-backup cycle failed");
        }
    }

    public void Dispose()
    {
        try { _cts.Cancel(); } catch { }
        _cts.Dispose();
        _log.LogInformation("BackgroundWorkHost stopped");
    }
}
