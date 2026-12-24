using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Services;

public enum FocusPhase
{
    Work,
    Break
}

/// <summary>
/// Lightweight local focus timer with optional Pomodoro work -> break cadence.
/// Only runs a 1s DispatcherTimer while an active session exists; auto-logs ActualMinutes to SQLite.
/// </summary>
public sealed class FocusTimerService
{
    private readonly IServiceProvider _services;
    private readonly DispatcherTimer _timer;

    public bool IsActive { get; private set; }
    public bool IsPaused { get; private set; }
    public bool StartedFromInspector { get; private set; }
    public FocusPhase Phase { get; private set; } = FocusPhase.Work;
    public bool IsBreak => IsActive && Phase == FocusPhase.Break;

    public bool PomodoroEnabled { get; private set; }
    public int PomodoroWorkMinutes { get; private set; } = 25;
    public int PomodoroBreakMinutes { get; private set; } = 5;
    public int CompletedPomodoros { get; private set; }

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

    public void ConfigurePomodoro(bool enabled, int workMinutes, int breakMinutes)
    {
        PomodoroEnabled = enabled;
        PomodoroWorkMinutes = Math.Clamp(workMinutes, 5, 180);
        PomodoroBreakMinutes = Math.Clamp(breakMinutes, 1, 60);
        StateChanged?.Invoke();
    }

    public void Start(Guid taskId, Guid instanceId, string title, int? estimatedMinutes = null, bool fromInspector = false)
    {
        if (IsActive && Phase == FocusPhase.Work && ElapsedSeconds >= 15)
            _ = LogElapsedAsync(InstanceId, ElapsedSeconds);

        TaskId = taskId;
        InstanceId = instanceId;
        TaskTitle = string.IsNullOrWhiteSpace(title) ? "Focus" : title.Trim();
        TargetMinutes = PomodoroEnabled
            ? PomodoroWorkMinutes
            : (estimatedMinutes is >= 1 and <= 240 ? estimatedMinutes.Value : 25);
        ElapsedSeconds = 0;
        Phase = FocusPhase.Work;
        CompletedPomodoros = 0;
        StartedFromInspector = fromInspector;
        IsActive = true;
        IsPaused = false;

        _timer.Start();
        StateChanged?.Invoke();
        var modeTag = PomodoroEnabled ? $"Pomodoro {TargetMinutes}m/{PomodoroBreakMinutes}m" : $"{TargetMinutes}m";
        _services.GetService<IToastService>()?.Info($"Focus started ({modeTag}): {TaskTitle}");
    }

    public void TogglePause()
    {
        if (!IsActive) return;
        IsPaused = !IsPaused;
        if (IsPaused) _timer.Stop();
        else _timer.Start();
        StateChanged?.Invoke();
    }

    public void SkipBreakAndStartNextBlock()
    {
        if (!IsActive || Phase != FocusPhase.Break) return;
        Phase = FocusPhase.Work;
        TargetMinutes = PomodoroWorkMinutes;
        ElapsedSeconds = 0;
        IsPaused = false;
        _timer.Start();
        StateChanged?.Invoke();
        _services.GetService<IToastService>()?.Info($"Next focus block ({TargetMinutes}m): {TaskTitle}");
    }

    public async Task StopAsync(bool completeTask = false, bool notifyOs = false)
    {
        if (!IsActive) return;
        _timer.Stop();

        var instId = InstanceId;
        var title = TaskTitle;
        var elapsed = Phase == FocusPhase.Work ? ElapsedSeconds : 0;

        IsActive = false;
        IsPaused = false;
        StartedFromInspector = false;
        Phase = FocusPhase.Work;
        ElapsedSeconds = 0;
        StateChanged?.Invoke();

        var logged = await LogElapsedAsync(instId, elapsed);

        if (notifyOs)
        {
            try
            {
                WindowsToastService.ShowFocusCompleteToast(title, logged);
            }
            catch { }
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
            if (PomodoroEnabled && Phase == FocusPhase.Work)
            {
                var logged = await LogElapsedAsync(InstanceId, ElapsedSeconds);
                CompletedPomodoros++;
                if (logged > 0) AppEvents.RaiseDataChanged();
                try { WindowsToastService.ShowFocusCompleteToast(TaskTitle, logged); } catch { }

                // Transition smoothly into Break phase
                Phase = FocusPhase.Break;
                TargetMinutes = PomodoroBreakMinutes;
                ElapsedSeconds = 0;
                StateChanged?.Invoke();
                _services.GetService<IToastService>()?.Success($"Block #{CompletedPomodoros} complete! Take a {PomodoroBreakMinutes}m break.");
                return;
            }

            if (PomodoroEnabled && Phase == FocusPhase.Break)
            {
                // Break complete: prepare next work block paused so user starts when ready
                Phase = FocusPhase.Work;
                TargetMinutes = PomodoroWorkMinutes;
                ElapsedSeconds = 0;
                IsPaused = true;
                _timer.Stop();
                StateChanged?.Invoke();
                _services.GetService<IToastService>()?.Info("Break finished — press Resume for your next focus block.");
                return;
            }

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
