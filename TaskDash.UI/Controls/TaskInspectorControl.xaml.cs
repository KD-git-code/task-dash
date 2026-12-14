using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Services;
using TaskDash.UI.Toasts;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Controls;

public partial class TaskInspectorControl : UserControl
{
    private readonly ITaskService _tasks;
    private readonly FocusTimerService? _focusTimer;
    private TaskItem? _currentTask;
    private Guid _instanceId;

    public event Action? CloseRequested;

    public TaskInspectorControl()
    {
        InitializeComponent();
        _tasks = App.Services.GetRequiredService<ITaskService>();
        _focusTimer = App.Services.GetService<FocusTimerService>();
        Loaded += (_, _) =>
        {
            if (_focusTimer != null)
            {
                _focusTimer.StateChanged -= OnFocusStateChanged;
                _focusTimer.StateChanged += OnFocusStateChanged;
            }
            SyncFocusState();
        };
        Unloaded += (_, _) =>
        {
            if (_focusTimer != null)
                _focusTimer.StateChanged -= OnFocusStateChanged;
        };
    }

    public async Task LoadAsync(Guid taskId, Guid instanceId)
    {
        _instanceId = instanceId;
        var task = await _tasks.GetTaskByIdAsync(taskId);
        if (task == null)
        {
            CloseRequested?.Invoke();
            return;
        }
        _currentTask = task;

        TitleText.Text = task.Title;
        CategoryText.Text = task.Category?.Name ?? "Uncategorized";
        PriorityText.Text = $"{task.Priority} priority";
        TypeText.Text = task.Type switch
        {
            TaskType.Daily => "Daily",
            TaskType.CustomRecurring => "Recurring",
            _ => "One-time"
        };

        var prereqs = await _tasks.GetPrerequisitesAsync(task.Id);
        var blocked = await _tasks.IsBlockedAsync(task.Id);
        if (blocked && prereqs.Count > 0)
        {
            BlockedText.Text = "Blocked by: " + string.Join(", ", prereqs.Select(p => p.Title));
            BlockedBanner.Visibility = Visibility.Visible;
        }
        else
        {
            BlockedBanner.Visibility = Visibility.Collapsed;
        }

        var inst = instanceId != Guid.Empty
            ? task.Instances?.FirstOrDefault(i => i.Id == instanceId)
            : task.Instances?.OrderByDescending(i => i.ScheduledDate).FirstOrDefault();

        if (inst != null)
            _instanceId = inst.Id;

        var schedDate = inst?.ScheduledDate ?? task.Deadline ?? task.StartDate;
        ScheduleText.Text = schedDate.HasValue
            ? $"Scheduled: {schedDate.Value:ddd, d MMM yyyy}" + (task.Deadline.HasValue ? $" · {task.Deadline.Value:HH:mm}" : "")
            : "Unscheduled";

        var est = task.EstimatedMinutes is > 0 ? $"{task.EstimatedMinutes}m est." : "No estimate";
        var act = inst?.ActualMinutes is > 0 ? $"{inst.ActualMinutes}m logged" : "0m logged";
        TimeSummaryText.Text = $"{est}  ·  {act}";
        ActualMinutesBox.Text = inst?.ActualMinutes?.ToString() ?? "";
        LogMinutesPanel.Visibility = _instanceId != Guid.Empty ? Visibility.Visible : Visibility.Collapsed;
        FocusBtn.IsEnabled = _instanceId != Guid.Empty;

        NotesBox.Text = task.Notes ?? "";
        SyncFocusState();
    }

    private void OnFocusStateChanged() => Dispatcher.Invoke(SyncFocusState);

    private void SyncFocusState()
    {
        var focusingThisInInspector = _focusTimer is { IsActive: true, StartedFromInspector: true };
        var anyFocusActive = _focusTimer is { IsActive: true };

        if (focusingThisInInspector && _focusTimer != null)
        {
            InspectorFocusPanel.Visibility = Visibility.Visible;
            var rem = _focusTimer.Remaining;
            InspectorFocusTimeText.Text = $"{(int)rem.TotalMinutes:00}:{rem.Seconds:00}";
            InspectorFocusProgress.Value = _focusTimer.ProgressFraction;
            InspectorFocusPauseBtn.Content = _focusTimer.IsPaused ? "▶ Resume" : "⏸ Pause";
            InspectorFocusStatusText.Text = _focusTimer.IsPaused ? "Paused" : "Editing locked";
            FocusBtn.Content = "Focusing…";
            FocusBtn.IsEnabled = false;
            SetEditingEnabled(false);
        }
        else
        {
            InspectorFocusPanel.Visibility = Visibility.Collapsed;
            FocusBtn.Content = "▶ Start Focus";
            FocusBtn.IsEnabled = _instanceId != Guid.Empty && !anyFocusActive;
            SetEditingEnabled(!anyFocusActive);
        }
    }

    private void SetEditingEnabled(bool enabled)
    {
        EditFullBtn.IsEnabled = enabled;
        SaveTemplateBtn.IsEnabled = enabled;
        RescheduleGrid.IsEnabled = enabled;
        LogMinutesPanel.IsEnabled = enabled;
        SaveNotesBtn.IsEnabled = enabled;
        NotesBox.IsReadOnly = !enabled;
        NotesBox.Opacity = enabled ? 1.0 : 0.65;
        CloseBtn.IsEnabled = enabled;
    }

    private void InspectorFocusPause_Click(object sender, RoutedEventArgs e) => _focusTimer?.TogglePause();

    private async void InspectorFocusComplete_Click(object sender, RoutedEventArgs e)
    {
        if (_focusTimer != null) await _focusTimer.StopAsync(completeTask: true);
        if (_currentTask != null) await LoadAsync(_currentTask.Id, _instanceId);
    }

    private async void InspectorFocusStop_Click(object sender, RoutedEventArgs e)
    {
        if (_focusTimer != null) await _focusTimer.StopAsync(completeTask: false);
        if (_currentTask != null) await LoadAsync(_currentTask.Id, _instanceId);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void EditFull_Click(object sender, RoutedEventArgs e)
    {
        if (_currentTask == null) return;
        var win = new AddTaskWindow(_currentTask, _instanceId == Guid.Empty ? null : _instanceId)
        {
            Owner = Window.GetWindow(this)
        };
        if (win.ShowDialog() == true)
            _ = LoadAsync(_currentTask.Id, _instanceId);
    }

    private void StartFocus_Click(object sender, RoutedEventArgs e)
    {
        if (_currentTask == null || _instanceId == Guid.Empty) return;
        _focusTimer?.Start(
            _currentTask.Id, _instanceId, _currentTask.Title, _currentTask.EstimatedMinutes, fromInspector: true);
    }

    private async void RescheduleToday_Click(object sender, RoutedEventArgs e)
        => await RescheduleAsync(DateTime.Today, "Today");

    private async void RescheduleTomorrow_Click(object sender, RoutedEventArgs e)
        => await RescheduleAsync(DateTime.Today.AddDays(1), "Tomorrow");

    private async void RescheduleNextWeek_Click(object sender, RoutedEventArgs e)
        => await RescheduleAsync(DateTime.Today.AddDays(7), "next week");

    private async Task RescheduleAsync(DateTime target, string label)
    {
        if (_currentTask == null) return;
        await _tasks.RescheduleTaskAsync(_currentTask.Id, _instanceId == Guid.Empty ? null : _instanceId, target);
        App.Services.GetService<IToastService>()?.Success($"Moved \"{_currentTask.Title}\" to {label}");
        AppEvents.RaiseDataChanged();
        await LoadAsync(_currentTask.Id, _instanceId);
    }

    private async void LogMinutes_Click(object sender, RoutedEventArgs e)
    {
        if (_currentTask == null || _instanceId == Guid.Empty) return;
        if (!int.TryParse(ActualMinutesBox.Text?.Trim(), out var mins) || mins < 0)
        {
            App.Services.GetService<IToastService>()?.Warning("Enter a valid number of minutes.");
            return;
        }
        await _tasks.SetActualMinutesAsync(_instanceId, mins);
        App.Services.GetService<IToastService>()?.Success($"Logged {mins}m on \"{_currentTask.Title}\"");
        AppEvents.RaiseDataChanged();
        await LoadAsync(_currentTask.Id, _instanceId);
    }

    private async void SaveNotes_Click(object sender, RoutedEventArgs e)
    {
        if (_currentTask == null) return;
        await _tasks.UpdateTaskNotesAsync(_currentTask.Id, NotesBox.Text);
        App.Services.GetService<IToastService>()?.Success("Notes saved.");
        AppEvents.RaiseDataChanged();
    }

    private async void SaveAsTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_currentTask == null) return;
        var templates = App.Services.GetService<ITemplateService>();
        if (templates == null) return;

        await templates.SaveCustomPackAsync(new RoutinePack
        {
            Id = "custom-" + Guid.NewGuid().ToString("N")[..8],
            Name = _currentTask.Title,
            Description = "Saved from task",
            IsBuiltIn = false,
            Items = new List<TaskTemplateItem>
            {
                new()
                {
                    Title = _currentTask.Title,
                    Notes = _currentTask.Notes,
                    Type = _currentTask.Type,
                    Priority = _currentTask.Priority,
                    EstimatedMinutes = _currentTask.EstimatedMinutes,
                    CategoryName = _currentTask.Category?.Name
                }
            }
        });
        App.Services.GetService<IToastService>()?.Success($"Saved \"{_currentTask.Title}\" as template.");
    }
}
