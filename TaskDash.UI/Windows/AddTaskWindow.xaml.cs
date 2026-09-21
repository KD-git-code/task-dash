using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;

namespace TaskDash.UI.Windows;

public partial class AddTaskWindow : Window
{
    private readonly ITaskService _taskService;
    public TaskItem? CreatedTask { get; private set; }

    public AddTaskWindow()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        Loaded += async (s, e) => await LoadCategoriesAsync();
    }

    private async Task LoadCategoriesAsync()
    {
        var cats = (await _taskService.GetCategoriesAsync()).ToList();
        CategoryBox.ItemsSource = cats;
        if (cats.Count > 0)
            CategoryBox.SelectedIndex = 0;
    }

    private void TypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (WeekdayPanel == null) return;
        WeekdayPanel.Visibility = TypeBox.SelectedIndex == 2
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        var title = TitleBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            MessageBox.Show("Title is required.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var task = new TaskItem
        {
            Title = title,
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            Priority = (Priority)PriorityBox.SelectedIndex,
            CategoryId = CategoryBox.SelectedValue as Guid?
        };

        if (DeadlinePicker.SelectedDate.HasValue)
            task.Deadline = DeadlinePicker.SelectedDate.Value.Date.AddHours(23).AddMinutes(59);

        switch (TypeBox.SelectedIndex)
        {
            case 0: // One-time
                task.Type = TaskType.OneTime;
                break;
            case 1: // Daily
                task.Type = TaskType.Daily;
                break;
            case 2: // Custom weekdays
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
                {
                    MessageBox.Show("Select at least one weekday.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                task.Recurrence = new RecurrenceRule
                {
                    Type = RecurrenceType.Weekly,
                    DaysOfWeek = string.Join(",", days),
                    Interval = 1
                };
                break;
        }

        try
        {
            CreatedTask = await _taskService.CreateTaskAsync(task);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Failed to create task:\n" + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
