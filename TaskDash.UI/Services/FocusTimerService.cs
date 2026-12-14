using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Services;

/// <summary>
/// Lightweight local focus timer (Pomodoro / estimated duration).
/// Only runs a 1s DispatcherTimer while an active session exists; auto-logs ActualMinutes to SQLite.
/// </summary>
public sealed class FocusTimerService
{
    private readonly IServiceProvider _services;
    private readonly DispatcherTimer _timer;

    public bool IsActive { get; private set; }
    public bool IsPaused { get; private set; }
    public bool StartedFromInspector { get; private set; }
    public Guid TaskId { get; private set; }
    public Guid InstanceId { get; private set; }
    public string TaskTitle { get; private set; } = "";
    public int TargetMinutes { get; private set; } = 25;
    public int ElapsedSeconds { get; private set; }
    public TimeSpan Remaining => TimeSpan.FromSeconds(Math.Max(0, TargetMinutes * 60 - ElapsedSeconds));
    public double ProgressFraction => TargetMinutes <= 0 ? 0 : Math.Clamp(ElapsedSeconds / (TargetMinutes * 60.0), 0.0, 1.0);

    public event Action? StateChanged;

    public FocusTimerService(IServiceProvider services)
    {
        _services = services;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick;
    }

    public void Start(Guid taskId, Guid instanceId, string title, int? estimatedMinutes = null, bool fromInspector = false)
    {
        if (IsActive && ElapsedSeconds >= 15)
            _ = LogElapsedAsync(InstanceId, ElapsedSeconds);

        TaskId = taskId;
        InstanceId = instanceId;
        TaskTitle = string.IsNullOrWhiteSpace(title) ? "Focus" : title.Trim();
        TargetMinutes = estimatedMinutes is >= 1 and <= 240 ? estimatedMinutes.Value : 25;
        ElapsedSeconds = 0;
        StartedFromInspector = fromInspector;
        IsActive = true;
        IsPaused = false;

        _timer.Start();
        StateChanged?.Invoke();
        _services.GetService<IToastService>()?.Info($"Focus started ({TargetMinutes}m): {TaskTitle}");
    }

    public void TogglePause()
    {
        if (!IsActive) return;
        IsPaused = !IsPaused;
        if (IsPaused) _timer.Stop();
        else _timer.Start();
        StateChanged?.Invoke();
    }

    public async Task StopAsync(bool completeTask = false, bool notifyOs = false)
    {
        if (!IsActive) return;
        _timer.Stop();

        var instId = InstanceId;
        var title = TaskTitle;
        var elapsed = ElapsedSeconds;

        IsActive = false;
        IsPaused = false;
        StartedFromInspector = false;
        ElapsedSeconds = 0;
        StateChanged?.Invoke();

        var logged = await LogElapsedAsync(instId, elapsed);

        if (notifyOs)
        {
            try
            {
                WindowsToastService.ShowFocusCompleteToast(title, logged);
            }
            catch
            {
                // ignore toast errors
            }
        }

        if (completeTask && instId != Guid.Empty)
        {
            using var scope = _services.CreateScope();
            var tasks = scope.ServiceProvider.GetRequiredService<ITaskService>();
            await tasks.CompleteInstanceAsync(instId);
        }

        if (logged > 0 || completeTask)
        {
            AppEvents.RaiseDataChanged();
            var toasts = _services.GetService<IToastService>();
            if (completeTask)
                toasts?.Success(logged > 0 ? $"Completed \"{title}\" ({logged}m logged)" : $"Completed \"{title}\"");
            else if (!notifyOs)
                toasts?.Info($"Focus ended — logged {logged}m on \"{title}\"");
        }
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        if (!IsActive || IsPaused) return;
        ElapsedSeconds++;
        if (ElapsedSeconds >= TargetMinutes * 60)
        {
            var title = TaskTitle;
            await StopAsync(completeTask: false, notifyOs: true);
            return;
        }
        StateChanged?.Invoke();
    }

    private async Task<int> LogElapsedAsync(Guid instanceId, int elapsedSeconds)
    {
        if (instanceId == Guid.Empty || elapsedSeconds < 15) return 0;
        var mins = Math.Max(1, (int)Math.Round(elapsedSeconds / 60.0));
        try
        {
            using var scope = _services.CreateScope();
            var tasks = scope.ServiceProvider.GetRequiredService<ITaskService>();
            await tasks.SetActualMinutesAsync(instanceId, mins);
            return mins;
        }
        catch
        {
            return 0;
        }
    }
}
