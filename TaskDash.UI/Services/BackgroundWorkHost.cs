using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Services;

/// <summary>
/// Owns reminder polling, auto-backup, and light maintenance. Non-blocking; uses scopes per cycle.
/// </summary>
public sealed class BackgroundWorkHost : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly ILogger<BackgroundWorkHost> _log;
    private readonly CancellationTokenSource _cts = new();
    private DispatcherTimer? _timer;
    private int _tick;

    public BackgroundWorkHost(IServiceProvider services, ILogger<BackgroundWorkHost> log)
    {
        _services = services;
        _log = log;
    }

    public void Start()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += async (_, _) => await OnTickAsync();
        _timer.Start();
        _log.LogInformation("BackgroundWorkHost started");

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(4000, _cts.Token);
                await RunBackupCycleAsync();
                await RunReminderCycleAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Background initial cycle failed");
            }
        }, _cts.Token);
    }

    private async Task OnTickAsync()
    {
        if (_cts.IsCancellationRequested) return;
        _tick++;
        try
        {
            await RunReminderCycleAsync();
            if (_tick % 10 == 0)
                await RunBackupCycleAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Background tick failed");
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
        _timer?.Stop();
        _cts.Cancel();
        _cts.Dispose();
        _log.LogInformation("BackgroundWorkHost stopped");
    }
}
