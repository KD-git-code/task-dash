using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Models;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.UI.Motion;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Windows;

public partial class AddTaskWindow : Window
{
    private readonly ITaskService _taskService;
    private readonly TaskItem? _editing;
    private readonly Guid? _instanceId; // when editing a specific occurrence
    private readonly DateTime? _presetDate;
    public TaskItem? ResultTask { get; private set; }

    public AddTaskWindow(TaskItem? existing = null, Guid? instanceId = null, DateTime? presetDate = null)
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        _editing = existing;
        _instanceId = instanceId;
        _presetDate = presetDate;

        InitTimeBoxes();

        if (_editing != null)
        {
            Title = "Edit Task";
            Loaded += (_, _) =>
            {
                if (SaveButton != null) SaveButton.Content = "Save";
                if (ChromeTitle != null) ChromeTitle.Text = "Edit Task";
            };
        }

        Loaded += async (_, _) =>
        {
            await PlayEnterMotionAsync();
            await LoadAsync();
            TitleBox.Focus();
        };
    }

    private async Task PlayEnterMotionAsync()
    {
        try
        {
            var motion = App.Services.GetService<IMotionService>();
            if (motion is { EffectiveEnabled: true } && RootFrame != null)
            {
                RootFrame.Opacity = 0;
                await Task.WhenAll(
                    motion.DialogOpacityAsync(RootFrame, 0, 1, 130),
                    motion.DialogScaleAsync(RootFrame, 0.97, 1.0, 130));
            }
        }
        catch { if (RootFrame != null) RootFrame.Opacity = 1; }
    }

    private void ShowValidation(string message)
    {
        ValidationText.Text = message;
        ValidationBanner.Visibility = Visibility.Visible;
    }

    private void ClearValidation()
    {
        ValidationBanner.Visibility = Visibility.Collapsed;
        ValidationText.Text = "";
        TitleBox.ClearValue(System.Windows.Controls.Border.BorderBrushProperty);
        TitleBox.ClearValue(System.Windows.Controls.Border.BorderThicknessProperty);
    }

    private void InitTimeBoxes()
    {
        for (int h = 0; h < 24; h++)
            HourBox.Items.Add(h.ToString("00"));
        for (int m = 0; m < 60; m += 5)
            MinuteBox.Items.Add(m.ToString("00"));
        HourBox.SelectedIndex = 21;
        MinuteBox.SelectedIndex = 0;
    }

    private async Task LoadAsync()
    {
        var rawCats = (await _taskService.GetCategoriesAsync()).ToList();
        var catItems = new List<Category> { new Category { Id = Guid.Empty, Name = "General" } };
        catItems.AddRange(rawCats);

        CategoryBox.DisplayMemberPath = "Name";
        CategoryBox.SelectedValuePath = "Id";
        CategoryBox.ItemsSource = catItems;

        // Dependency candidates: all active tasks except the one being edited
        var active = (await _taskService.GetActiveTasksAsync()).ToList();
        if (_editing != null)
            active = active.Where(t => t.Id != _editing.Id).ToList();
        var depItems = new List<TaskItem> { new TaskItem { Id = Guid.Empty, Title = "(none)" } };
        depItems.AddRange(active.OrderBy(t => t.Title));
        DependsOnBox.DisplayMemberPath = "Title";
        DependsOnBox.SelectedValuePath = "Id";
        DependsOnBox.ItemsSource = depItems;
        DependsOnBox.SelectedIndex = 0;

        if (_editing == null)
        {
            CategoryBox.SelectedIndex = 0;
            DeadlinePicker.SelectedDate = _presetDate?.Date;
            UpdateDeadlineTimeState();
            return;
        }

        TagsBox.Text = await _taskService.GetTaskTagsTextAsync(_editing.Id);
        TitleBox.Text = _editing.Title;
        NotesBox.Text = _editing.Notes ?? "";
        EstimatedMinutesBox.Text = _editing.EstimatedMinutes?.ToString() ?? "";
        PriorityBox.SelectedIndex = (int)_editing.Priority;

        if (_editing.CategoryId.HasValue)
        {
            CategoryBox.SelectedValue = _editing.CategoryId.Value;
            if (CategoryBox.SelectedIndex < 0)
                CategoryBox.SelectedIndex = 0;
        }
        else
        {
            CategoryBox.SelectedIndex = 0;
        }

        if (_editing.Deadline.HasValue)
        {
            DeadlinePicker.SelectedDate = _editing.Deadline.Value.Date;
            HourBox.SelectedIndex = _editing.Deadline.Value.Hour;
            var minute = _editing.Deadline.Value.Minute;
            var idx = MinuteBox.Items.Cast<string>()
                .Select((s, i) => (s, i))
                .OrderBy(x => Math.Abs(int.Parse(x.s) - minute))
                .First().i;
            MinuteBox.SelectedIndex = idx;
        }
        else
        {
            DeadlinePicker.SelectedDate = null;
        }
        UpdateDeadlineTimeState();

        // Type + recurrence
        TypeBox.SelectedIndex = _editing.Type switch
        {
            TaskType.Daily => 1,
            TaskType.CustomRecurring => 2,
            _ => 0
        };
        LoadRecurrenceUi(_editing);

        // Existing dependency
        var prereqs = await _taskService.GetPrerequisitesAsync(_editing.Id);
        if (prereqs.Count > 0)
            DependsOnBox.SelectedValue = prereqs[0].Id;

        // Reminder
        if (_editing.Reminders != null && _editing.Reminders.Count > 0)
        {
            var offset = _editing.Reminders.First().OffsetBeforeDeadline;
            ReminderBox.SelectedIndex = offset.TotalMinutes switch
            {
                0 => 1,
                15 => 2,
                30 => 3,
                60 => 4,
                1440 => 5,
                _ => 0
            };
        }
    }

    private void UpdateDeadlineTimeState()
    {
        var hasDate = DeadlinePicker.SelectedDate.HasValue;
        HourBox.IsEnabled = hasDate;
        MinuteBox.IsEnabled = hasDate;
    }

    private void DeadlinePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateDeadlineTimeState();
    }

    private void ClearDeadline_Click(object sender, RoutedEventArgs e)
    {
        DeadlinePicker.SelectedDate = null;
        UpdateDeadlineTimeState();
    }

    private void LoadRecurrenceUi(TaskItem task)
    {
        if (task.Type != TaskType.CustomRecurring || task.Recurrence == null)
            return;

        var r = task.Recurrence;
        switch (r.Type)
        {
            case RecurrenceType.Daily:
                RecurrenceKindBox.SelectedIndex = 1;
                IntervalBox.Text = Math.Max(1, r.Interval).ToString();
                break;
            case RecurrenceType.Weekly when r.Interval > 1:
                RecurrenceKindBox.SelectedIndex = 2;
                IntervalBox.Text = r.Interval.ToString();
                SetWeekdays(r.DaysOfWeek);
                break;
            case RecurrenceType.Weekly:
                RecurrenceKindBox.SelectedIndex = 0;
                SetWeekdays(r.DaysOfWeek);
                break;
            case RecurrenceType.Monthly when r.MonthlyMode == MonthlyRecurrenceMode.LastWeekday:
                RecurrenceKindBox.SelectedIndex = 4;
                var wd = r.Weekday ?? 1;
                LastWeekdayBox.SelectedIndex = wd == 0 ? 6 : Math.Clamp(wd - 1, 0, 5);
                break;
            case RecurrenceType.Monthly:
                RecurrenceKindBox.SelectedIndex = 3;
                DayOfMonthBox.Text = (r.DayOfMonth ?? 1).ToString();
                break;
        }
    }

    private void SetWeekdays(string? daysOfWeek)
    {
        Mon.IsChecked = Tue.IsChecked = Wed.IsChecked = Thu.IsChecked =
            Fri.IsChecked = Sat.IsChecked = Sun.IsChecked = false;
        if (string.IsNullOrWhiteSpace(daysOfWeek)) return;
        foreach (var part in daysOfWeek.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(part, out var d)) continue;
            switch (d)
            {
                case 0: Sun.IsChecked = true; break;
                case 1: Mon.IsChecked = true; break;
                case 2: Tue.IsChecked = true; break;
                case 3: Wed.IsChecked = true; break;
                case 4: Thu.IsChecked = true; break;
                case 5: Fri.IsChecked = true; break;
                case 6: Sat.IsChecked = true; break;
            }
        }
    }

    private void TypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecurrencePanel == null) return;
        RecurrencePanel.Visibility = TypeBox.SelectedIndex == 2
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void RecurrenceKindBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (WeekdayPanel == null) return;
        var kind = RecurrenceKindBox.SelectedIndex;
        WeekdayPanel.Visibility = (kind is 0 or 2) ? Visibility.Visible : Visibility.Collapsed;
        IntervalPanel.Visibility = (kind is 1 or 2) ? Visibility.Visible : Visibility.Collapsed;
        DayOfMonthPanel.Visibility = kind == 3 ? Visibility.Visible : Visibility.Collapsed;
        LastWeekdayPanel.Visibility = kind == 4 ? Visibility.Visible : Visibility.Collapsed;
        IntervalUnitLabel.Text = kind == 2 ? "week(s)" : "day(s)";
    }

    private DateTime? GetDeadline()
    {
        if (!DeadlinePicker.SelectedDate.HasValue)
            return null;
        var hour = HourBox.SelectedIndex >= 0 ? HourBox.SelectedIndex : 21;
        var minute = 0;
        if (MinuteBox.SelectedItem is string ms && int.TryParse(ms, out var m))
            minute = m;
        return DeadlinePicker.SelectedDate.Value.Date.AddHours(hour).AddMinutes(minute);
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        ClearValidation();

        var request = BuildWriteRequest();
        var preCheck = TaskWriteValidator.Validate(request);
        if (!preCheck.Succeeded)
        {
            if (string.IsNullOrWhiteSpace(request.Title))
            {
                TitleBox.BorderBrush = (System.Windows.Media.Brush)FindResource("Theme.Danger");
                TitleBox.BorderThickness = new Thickness(1.5);
                TitleBox.Focus();
            }
            ShowValidation(string.Join("\n", preCheck.Errors));
            return;
        }

        try
        {
            if (_editing == null)
            {
                var res = await _taskService.CreateFromWriteAsync(request);
                if (!res.Succeeded)
                {
                    ShowValidation(string.Join("\n", res.Errors));
                    return;
                }
                ResultTask = res.Value;
                App.Services.GetService<IToastService>()?.Success($"Added \"{ResultTask?.Title}\"");
            }
            else
            {
                request.Id = _editing.Id;
                var isRecurring = _editing.Type is TaskType.Daily or TaskType.CustomRecurring;

                if (isRecurring)
                {
                    var dlg = new RecurrenceScopeDialog(
                        "This is a recurring task. Apply edits to:",
                        isDelete: false) { Owner = this };
                    if (dlg.ShowDialog() != true)
                        return;

                    var updated = new TaskItem { Id = _editing.Id };
                    TaskWriteValidator.ApplyToEntity(request, updated);
                    await _taskService.UpdateRecurringTaskAsync(_editing.Id, _instanceId, updated, dlg.SelectedScope);
                    await _taskService.SetTaskTagsAsync(_editing.Id, request.TagsText);
                    await ApplyDependencyAsync(_editing.Id);
                    ResultTask = _editing;
                }
                else
                {
                    var res = await _taskService.UpdateFromWriteAsync(request);
                    if (!res.Succeeded)
                    {
                        ShowValidation(string.Join("\n", res.Errors));
                        return;
                    }
                    await _taskService.EnsureInstancesAroundTodayAsync();
                    ResultTask = _editing;
                }

                App.Services.GetService<IToastService>()?.Success("Task saved.");
            }

            AppEvents.RaiseDataChanged();
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            ShowValidation("Failed to save task: " + ex.Message);
        }
    }

    private TaskWriteRequest BuildWriteRequest()
    {
        var type = TypeBox.SelectedIndex switch
        {
            1 => TaskType.Daily,
            2 => TaskType.CustomRecurring,
            _ => TaskType.OneTime
        };

        var reminderOffset = ReminderBox.SelectedIndex switch
        {
            1 => 0,
            2 => 15,
            3 => 30,
            4 => 60,
            5 => 1440,
            _ => -1
        };

        var req = new TaskWriteRequest
        {
            Id = _editing?.Id,
            Title = TitleBox.Text?.Trim() ?? "",
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            Type = type,
            Priority = (Priority)Math.Clamp(PriorityBox.SelectedIndex, 0, 3),
            CategoryId = GetSelectedGuid(CategoryBox),
            StartDate = _editing?.StartDate,
            Deadline = GetDeadline(),
            EstimatedMinutes = ParseEstimatedMinutes(),
            TagsText = TagsBox.Text,
            DependsOnTaskId = GetSelectedGuid(DependsOnBox),
            ReminderEnabled = reminderOffset >= 0,
            ReminderOffsetMinutes = Math.Max(0, reminderOffset)
        };

        if (type == TaskType.CustomRecurring)
        {
            var kind = RecurrenceKindBox.SelectedIndex;
            if (!int.TryParse(IntervalBox.Text?.Trim(), out var interval))
                interval = 1;

            switch (kind)
            {
                case 0: // selected weekdays
                    req.RecurrenceType = RecurrenceType.Weekly;
                    req.RecurrenceInterval = 1;
                    req.DaysOfWeek = CollectWeekdaysOrEmpty();
                    break;
                case 1: // every N days
                    req.RecurrenceType = RecurrenceType.Daily;
                    req.RecurrenceInterval = interval;
                    break;
                case 2: // every N weeks
                    req.RecurrenceType = RecurrenceType.Weekly;
                    req.RecurrenceInterval = interval;
                    req.DaysOfWeek = CollectWeekdaysOrEmpty();
                    break;
                case 3: // monthly day of month
                    req.RecurrenceType = RecurrenceType.Monthly;
                    req.RecurrenceInterval = 1;
                    req.MonthlyMode = MonthlyRecurrenceMode.DayOfMonth;
                    req.DayOfMonth = int.TryParse(DayOfMonthBox.Text?.Trim(), out var dom) ? dom : 0;
                    break;
                case 4: // last weekday
                    req.RecurrenceType = RecurrenceType.Monthly;
                    req.RecurrenceInterval = 1;
                    req.MonthlyMode = MonthlyRecurrenceMode.LastWeekday;
                    // ComboBox: 0=Mon..6=Sun → DayOfWeek: 1..6, 0
                    req.Weekday = LastWeekdayBox.SelectedIndex == 6 ? 0 : LastWeekdayBox.SelectedIndex + 1;
                    break;
            }
        }

        return req;
    }

    private string CollectWeekdaysOrEmpty()
    {
        var days = new List<int>();
        if (Mon.IsChecked == true) days.Add(1);
        if (Tue.IsChecked == true) days.Add(2);
        if (Wed.IsChecked == true) days.Add(3);
        if (Thu.IsChecked == true) days.Add(4);
        if (Fri.IsChecked == true) days.Add(5);
        if (Sat.IsChecked == true) days.Add(6);
        if (Sun.IsChecked == true) days.Add(0);
        return string.Join(",", days);
    }

    private async Task ApplyDependencyAsync(Guid taskId)
    {
        // Clear existing, then set new if chosen
        var existing = await _taskService.GetPrerequisitesAsync(taskId);
        foreach (var p in existing)
            await _taskService.RemoveDependencyAsync(taskId, p.Id);

        var depId = GetSelectedGuid(DependsOnBox);
        if (depId.HasValue && depId.Value != Guid.Empty)
            await _taskService.AddDependencyAsync(taskId, depId.Value);
    }


    private static Guid? GetSelectedGuid(System.Windows.Controls.Primitives.Selector box)
    {
        var v = box.SelectedValue;
        if (v is Guid g && g != Guid.Empty) return g;
        if (v != null && Guid.TryParse(v.ToString(), out var parsed) && parsed != Guid.Empty)
            return parsed;
        return null;
    }

    private int? ParseEstimatedMinutes()
    {
        if (int.TryParse(EstimatedMinutesBox.Text?.Trim(), out var m) && m > 0)
            return m;
        return null;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
            try { DragMove(); } catch { }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
