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
        BlockedChipsPanel.Children.Clear();
        if (blocked && prereqs.Count > 0)
        {
            foreach (var p in prereqs)
                BlockedChipsPanel.Children.Add(BuildTaskJumpChip(p));
            BlockedBanner.Visibility = Visibility.Visible;
        }
        else
        {
            BlockedBanner.Visibility = Visibility.Collapsed;
        }

        var dependents = await _tasks.GetDependentsAsync(task.Id);
        UnblocksChipsPanel.Children.Clear();
        if (dependents.Count > 0)
        {
            foreach (var d in dependents)
                UnblocksChipsPanel.Children.Add(BuildTaskJumpChip(d));
            UnblocksBanner.Visibility = Visibility.Visible;
        }
        else
        {
            UnblocksBanner.Visibility = Visibility.Collapsed;
        }

        var inst = instanceId != Guid.Empty
            ? task.Instances?.FirstOrDefault(i => i.Id == instanceId)
            : task.Instances?.OrderByDescending(i => i.ScheduledDate).FirstOrDefault();

        if (inst != null)
            _instanceId = inst.Id;

        var schedDate = inst?.ScheduledDate ?? task.Deadline ?? task.StartDate;
        var isDone = inst?.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate;
        var overdueDays = (!isDone && schedDate.HasValue && schedDate.Value.Date < DateTime.Today)
            ? (DateTime.Today - schedDate.Value.Date).Days : 0;
        if (!isDone && !task.IsArchived && (task.DeferredCount >= 3 || overdueDays >= 7))
        {
            AgingText.Text = task.DeferredCount >= 3
                ? $"Deferred {task.DeferredCount}× — consider breaking this into smaller checklist steps, rescheduling, or archiving."
                : $"Overdue for {overdueDays} days — consider breaking it down, rescheduling, or archiving.";
            AgingBanner.Visibility = Visibility.Visible;
        }
        else
        {
            AgingBanner.Visibility = Visibility.Collapsed;
        }

        await RenderSubtasksAsync(task.Id);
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
            InspectorFocusPhaseLabel.Text = _focusTimer.IsBreak
                ? $"BREAK · Block #{_focusTimer.CompletedPomodoros}"
                : (_focusTimer.PomodoroEnabled ? $"POMODORO #{_focusTimer.CompletedPomodoros + 1}" : "FOCUSING");
            InspectorFocusStatusText.Text = _focusTimer.IsBreak
                ? "Take a breather"
                : (_focusTimer.IsPaused ? "Paused" : "Editing locked");
            InspectorSkipBreakBtn.Visibility = _focusTimer.IsBreak ? Visibility.Visible : Visibility.Collapsed;
            FocusBtn.Content = _focusTimer.IsBreak ? "On Break…" : "Focusing…";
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
        ChecklistCard.IsEnabled = enabled;
        NotesBox.IsReadOnly = !enabled;
        NotesBox.Opacity = enabled ? 1.0 : 0.65;
        CloseBtn.IsEnabled = enabled;
    }

    private void InspectorSkipBreak_Click(object sender, RoutedEventArgs e) => _focusTimer?.SkipBreakAndStartNextBlock();

    private Button BuildTaskJumpChip(TaskItem target)
    {
        var btn = new Button
        {
            Content = "↗ " + target.Title,
            Style = (Style)FindResource("BtnSubtle"),
            Padding = new Thickness(8, 3, 8, 3),
            FontSize = 11.5,
            Margin = new Thickness(0, 0, 6, 4),
            ToolTip = $"Open \"{target.Title}\" in Task Inspector"
        };
        btn.Click += (_, _) =>
        {
            if (Window.GetWindow(this) is MainWindow mw)
                mw.OpenInspector(target.Id, Guid.Empty);
        };
        return btn;
    }

    private async Task RenderSubtasksAsync(Guid taskId)
    {
        var subs = await _tasks.GetSubtasksAsync(taskId);
        SubtasksPanel.Children.Clear();
        var done = subs.Count(s => s.IsCompleted);
        ChecklistCountText.Text = subs.Count == 0 ? "No steps yet" : $"{done} / {subs.Count}";
        ChecklistProgress.Visibility = subs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ChecklistProgress.Value = subs.Count == 0 ? 0 : (double)done / subs.Count;

        foreach (var sub in subs)
        {
            var id = sub.Id;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cb = new CheckBox
            {
                IsChecked = sub.IsCompleted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            cb.Click += async (_, _) =>
            {
                await _tasks.ToggleSubtaskAsync(id);
                await RenderSubtasksAsync(taskId);
                AppEvents.RaiseDataChanged();
            };
            Grid.SetColumn(cb, 0);
            row.Children.Add(cb);

            var tb = new TextBlock
            {
                Text = sub.Title,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                TextDecorations = sub.IsCompleted ? TextDecorations.Strikethrough : null
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, sub.IsCompleted ? "Theme.TextMuted" : "Theme.TextPrimary");
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);

            var del = new Button
            {
                Content = "✕",
                Style = (Style)FindResource("BtnGhost"),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6, 2, 6, 2),
                FontSize = 10.5,
                ToolTip = "Delete step"
            };
            del.Click += async (_, _) =>
            {
                await _tasks.DeleteSubtaskAsync(id);
                await RenderSubtasksAsync(taskId);
                AppEvents.RaiseDataChanged();
            };
            Grid.SetColumn(del, 2);
            row.Children.Add(del);

            SubtasksPanel.Children.Add(row);
        }
    }

    private async void AddSubtask_Click(object sender, RoutedEventArgs e) => await AddSubtaskCoreAsync();

    private async void NewSubtaskBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            e.Handled = true;
            await AddSubtaskCoreAsync();
        }
    }

    private async Task AddSubtaskCoreAsync()
    {
        if (_currentTask == null) return;
        var title = NewSubtaskBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(title)) return;
        NewSubtaskBox.Text = "";
        await _tasks.AddSubtaskAsync(_currentTask.Id, title);
        await RenderSubtasksAsync(_currentTask.Id);
        AppEvents.RaiseDataChanged();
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
