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
    public TaskItem? ResultTask { get; private set; }

    public AddTaskWindow(TaskItem? existing = null)
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        _editing = existing;

        InitTimeBoxes();

        if (_editing != null)
        {
            Title = "Edit Task";
            Loaded += (s, e) => { if (SaveButton != null) SaveButton.Content = "Save"; };
        }

        Loaded += async (s, e) => await LoadAsync();
    }

    private void InitTimeBoxes()
    {
        for (int h = 0; h < 24; h++)
            HourBox.Items.Add(h.ToString("00"));
        for (int m = 0; m < 60; m += 5)
            MinuteBox.Items.Add(m.ToString("00"));

        // Defaults: 21:00
        HourBox.SelectedIndex = 21;
        MinuteBox.SelectedIndex = 0; // 00
    }

    private async Task LoadAsync()
    {
        var cats = (await _taskService.GetCategoriesAsync()).ToList();
        CategoryBox.ItemsSource = cats;

        if (_editing == null)
        {
            if (cats.Count > 0) CategoryBox.SelectedIndex = 0;
            // Default deadline date = today
            DeadlinePicker.SelectedDate = DateTime.Today;
            return;
        }

        TagsBox.Text = await _taskService.GetTaskTagsTextAsync(_editing.Id);

        TitleBox.Text = _editing.Title;
        NotesBox.Text = _editing.Notes ?? "";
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
            // Snap to nearest 5-minute slot
            var idx = MinuteBox.Items.Cast<string>()
                .Select((s, i) => (s, i))
                .OrderBy(x => Math.Abs(int.Parse(x.s) - minute))
                .First().i;
            MinuteBox.SelectedIndex = idx;
        }

        switch (_editing.Type)
        {
            case TaskType.OneTime:
                TypeBox.SelectedIndex = 0;
                break;
            case TaskType.Daily:
                TypeBox.SelectedIndex = 1;
                break;
            case TaskType.CustomRecurring:
                TypeBox.SelectedIndex = 2;
                WeekdayPanel.Visibility = Visibility.Visible;
                if (_editing.Recurrence?.DaysOfWeek != null)
                {
                    var days = _editing.Recurrence.DaysOfWeek.Split(',').Select(int.Parse).ToHashSet();
                    Mon.IsChecked = days.Contains(1);
                    Tue.IsChecked = days.Contains(2);
                    Wed.IsChecked = days.Contains(3);
                    Thu.IsChecked = days.Contains(4);
                    Fri.IsChecked = days.Contains(5);
                    Sat.IsChecked = days.Contains(6);
                    Sun.IsChecked = days.Contains(0);
                }
                break;
        }

        var rem = _editing.Reminders?.FirstOrDefault(r => r.IsEnabled);
        if (rem == null)
            ReminderBox.SelectedIndex = 0;
        else if (rem.OffsetBeforeDeadline == TimeSpan.Zero)
            ReminderBox.SelectedIndex = 1;
        else if (rem.OffsetBeforeDeadline == TimeSpan.FromMinutes(15))
            ReminderBox.SelectedIndex = 2;
        else if (rem.OffsetBeforeDeadline == TimeSpan.FromMinutes(30))
            ReminderBox.SelectedIndex = 3;
        else if (rem.OffsetBeforeDeadline == TimeSpan.FromHours(1))
            ReminderBox.SelectedIndex = 4;
        else if (rem.OffsetBeforeDeadline == TimeSpan.FromDays(1))
            ReminderBox.SelectedIndex = 5;
        else
            ReminderBox.SelectedIndex = 1;
    }

    private void TypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (WeekdayPanel == null) return;
        WeekdayPanel.Visibility = TypeBox.SelectedIndex == 2
            ? Visibility.Visible
            : Visibility.Collapsed;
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
            MessageBox.Show("Title is required.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            if (_editing == null)
            {
                var task = BuildNewTask(title);
                ApplyReminder(task);
                ResultTask = await _taskService.CreateTaskAsync(task);
                await _taskService.SetTaskTagsAsync(ResultTask.Id, TagsBox.Text);
            }
            else
            {
                ApplyToExisting(_editing, title);
                ApplyReminder(_editing);
                await _taskService.UpdateTaskAsync(_editing);
                await _taskService.SetTaskTagsAsync(_editing.Id, TagsBox.Text);
                await _taskService.EnsureInstancesAroundTodayAsync();
                ResultTask = _editing;
            }

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Failed to save task:\n" + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private TaskItem BuildNewTask(string title)
    {
        var task = new TaskItem
        {
            Title = title,
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            Priority = (Priority)PriorityBox.SelectedIndex,
            CategoryId = CategoryBox.SelectedValue as Guid?,
            Deadline = GetDeadline()
        };

        ApplyTypeAndRecurrence(task);
        return task;
    }

    private void ApplyToExisting(TaskItem task, string title)
    {
        task.Title = title;
        task.Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();
        task.Priority = (Priority)PriorityBox.SelectedIndex;
        task.CategoryId = CategoryBox.SelectedValue as Guid?;
        task.Deadline = GetDeadline();
        ApplyTypeAndRecurrence(task);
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
                var days = new List<int>();
                if (Mon.IsChecked == true) days.Add(1);
                if (Tue.IsChecked == true) days.Add(2);
                if (Wed.IsChecked == true) days.Add(3);
                if (Thu.IsChecked == true) days.Add(4);
                if (Fri.IsChecked == true) days.Add(5);
                if (Sat.IsChecked == true) days.Add(6);
                if (Sun.IsChecked == true) days.Add(0);
                if (days.Count == 0)
                    throw new InvalidOperationException("Select at least one weekday for custom recurrence.");

                if (task.Recurrence == null)
                    task.Recurrence = new RecurrenceRule { TaskId = task.Id };

                task.Recurrence.Type = RecurrenceType.Weekly;
                task.Recurrence.DaysOfWeek = string.Join(",", days);
                task.Recurrence.Interval = 1;
                break;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
