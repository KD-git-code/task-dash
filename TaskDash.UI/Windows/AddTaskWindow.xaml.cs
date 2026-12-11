using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;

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

        Loaded += async (_, _) => await LoadAsync();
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
        var cats = (await _taskService.GetCategoriesAsync()).ToList();
        CategoryBox.DisplayMemberPath = "Name";
        CategoryBox.SelectedValuePath = "Id";
        CategoryBox.ItemsSource = cats;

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
            if (cats.Count > 0) CategoryBox.SelectedIndex = 0;
            DeadlinePicker.SelectedDate = _presetDate?.Date ?? DateTime.Today;
            return;
        }

        TagsBox.Text = await _taskService.GetTaskTagsTextAsync(_editing.Id);
        TitleBox.Text = _editing.Title;
        NotesBox.Text = _editing.Notes ?? "";
        EstimatedMinutesBox.Text = _editing.EstimatedMinutes?.ToString() ?? "";
        PriorityBox.SelectedIndex = (int)_editing.Priority;

        if (_editing.CategoryId.HasValue)
            CategoryBox.SelectedValue = _editing.CategoryId.Value;
        else if (cats.Count > 0)
            CategoryBox.SelectedIndex = 0;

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
                LastWeekdayBox.SelectedIndex = r.Weekday ?? 0;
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
        var title = TitleBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            TitleBox.BorderBrush = (System.Windows.Media.Brush)FindResource("Theme.Danger");
            TitleBox.BorderThickness = new Thickness(1.5);
            TitleBox.Focus();
            return;
        }
        TitleBox.ClearValue(System.Windows.Controls.Border.BorderBrushProperty);
        TitleBox.ClearValue(System.Windows.Controls.Border.BorderThicknessProperty);

        try
        {
            if (_editing == null)
            {
                var task = BuildNewTask(title);
                ApplyReminder(task);
                ResultTask = await _taskService.CreateTaskAsync(task);
                await _taskService.SetTaskTagsAsync(ResultTask.Id, TagsBox.Text);
                await ApplyDependencyAsync(ResultTask.Id);
            }
            else
            {
                var isRecurring = _editing.Type is TaskType.Daily or TaskType.CustomRecurring;
                RecurrenceEditScope scope = RecurrenceEditScope.EntireSeries;

                if (isRecurring)
                {
                    var dlg = new RecurrenceScopeDialog(
                        "This is a recurring task. Apply edits to:",
                        isDelete: false) { Owner = this };
                    if (dlg.ShowDialog() != true)
                        return;
                    scope = dlg.SelectedScope;
                }

                var updated = BuildNewTask(title);
                updated.Id = _editing.Id;
                ApplyReminder(updated);

                if (isRecurring)
                {
                    await _taskService.UpdateRecurringTaskAsync(_editing.Id, _instanceId, updated, scope);
                }
                else
                {
                    ApplyToExisting(_editing, title);
                    ApplyReminder(_editing);
                    await _taskService.UpdateTaskAsync(_editing);
                    await _taskService.EnsureInstancesAroundTodayAsync();
                }

                await _taskService.SetTaskTagsAsync(_editing.Id, TagsBox.Text);
                await ApplyDependencyAsync(_editing.Id);
                ResultTask = _editing;
            }

            AppEvents.RaiseDataChanged();
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Failed to save task:\n" + ex.Message, "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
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

    private TaskItem BuildNewTask(string title)
    {
        var task = new TaskItem
        {
            Title = title,
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            Priority = (Priority)PriorityBox.SelectedIndex,
            CategoryId = GetSelectedGuid(CategoryBox),
            Deadline = GetDeadline(),
            EstimatedMinutes = ParseEstimatedMinutes()
        };
        ApplyTypeAndRecurrence(task);
        return task;
    }

    private void ApplyToExisting(TaskItem task, string title)
    {
        task.Title = title;
        task.Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();
        task.Priority = (Priority)PriorityBox.SelectedIndex;
        task.CategoryId = GetSelectedGuid(CategoryBox);
        task.Deadline = GetDeadline();
        task.EstimatedMinutes = ParseEstimatedMinutes();
        ApplyTypeAndRecurrence(task);
    }

    private int? ParseEstimatedMinutes()
    {
        if (int.TryParse(EstimatedMinutesBox.Text?.Trim(), out var m) && m > 0)
            return m;
        return null;
    }

    private void ApplyReminder(TaskItem task)
    {
        task.Reminders ??= new List<Reminder>();
        task.Reminders.Clear();

        TimeSpan? offset = ReminderBox.SelectedIndex switch
        {
            1 => TimeSpan.Zero,
            2 => TimeSpan.FromMinutes(15),
            3 => TimeSpan.FromMinutes(30),
            4 => TimeSpan.FromHours(1),
            5 => TimeSpan.FromDays(1),
            _ => null
        };

        if (offset.HasValue)
        {
            task.Reminders.Add(new Reminder
            {
                TaskId = task.Id,
                OffsetBeforeDeadline = offset.Value,
                IsEnabled = true
            });
        }
    }

    private void ApplyTypeAndRecurrence(TaskItem task)
    {
        switch (TypeBox.SelectedIndex)
        {
            case 0:
                task.Type = TaskType.OneTime;
                task.Recurrence = null;
                break;
            case 1:
                task.Type = TaskType.Daily;
                task.Recurrence = null;
                break;
            case 2:
                task.Type = TaskType.CustomRecurring;
                task.Recurrence ??= new RecurrenceRule { TaskId = task.Id };
                ApplyCustomRecurrenceRule(task.Recurrence);
                break;
        }
    }

    private void ApplyCustomRecurrenceRule(RecurrenceRule rule)
    {
        var kind = RecurrenceKindBox.SelectedIndex;
        if (!int.TryParse(IntervalBox.Text?.Trim(), out var interval) || interval < 1)
            interval = 1;

        switch (kind)
        {
            case 0: // selected weekdays
                rule.Type = RecurrenceType.Weekly;
                rule.Interval = 1;
                rule.DaysOfWeek = CollectWeekdays();
                rule.MonthlyMode = MonthlyRecurrenceMode.DayOfMonth;
                rule.DayOfMonth = null;
                rule.Weekday = null;
                break;
            case 1: // every N days
                rule.Type = RecurrenceType.Daily;
                rule.Interval = interval;
                rule.DaysOfWeek = null;
                break;
            case 2: // every N weeks
                rule.Type = RecurrenceType.Weekly;
                rule.Interval = interval;
                rule.DaysOfWeek = CollectWeekdays();
                break;
            case 3: // monthly day of month
                rule.Type = RecurrenceType.Monthly;
                rule.Interval = 1;
                rule.MonthlyMode = MonthlyRecurrenceMode.DayOfMonth;
                if (!int.TryParse(DayOfMonthBox.Text?.Trim(), out var dom) || dom < 1 || dom > 31)
                    dom = 1;
                rule.DayOfMonth = dom;
                rule.Weekday = null;
                rule.DaysOfWeek = null;
                break;
            case 4: // last weekday
                rule.Type = RecurrenceType.Monthly;
                rule.Interval = 1;
                rule.MonthlyMode = MonthlyRecurrenceMode.LastWeekday;
                rule.Weekday = LastWeekdayBox.SelectedIndex; // 0=Sun … 6=Sat
                rule.DayOfMonth = null;
                rule.DaysOfWeek = null;
                break;
        }
    }

    private string CollectWeekdays()
    {
        var days = new List<int>();
        if (Mon.IsChecked == true) days.Add(1);
        if (Tue.IsChecked == true) days.Add(2);
        if (Wed.IsChecked == true) days.Add(3);
        if (Thu.IsChecked == true) days.Add(4);
        if (Fri.IsChecked == true) days.Add(5);
        if (Sat.IsChecked == true) days.Add(6);
        if (Sun.IsChecked == true) days.Add(0);
        if (days.Count == 0)
            throw new InvalidOperationException("Select at least one weekday for this recurrence pattern.");
        return string.Join(",", days);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
