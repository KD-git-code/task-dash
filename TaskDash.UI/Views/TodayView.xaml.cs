using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;

namespace TaskDash.UI.Views;

public partial class TodayView : UserControl
{
    private readonly ITaskService _taskService;

    public TodayView()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        Loaded += async (s, e) => await LoadTodayAsync();
    }

    private async Task LoadTodayAsync()
    {
        DateHeader.Text = DateTime.Now.ToString("dddd, d MMMM yyyy");

        await _taskService.GenerateInstancesForDateRangeAsync(DateTime.Today.AddDays(-7), DateTime.Today.AddDays(7));

        var instances = (await _taskService.GetInstancesForDateAsync(DateTime.Today)).ToList();

        var items = instances.Select(i => new TodayTaskItem
        {
            InstanceId = i.Id,
            Title = i.Task.Title,
            IsCompleted = i.Status == CompletionStatus.Completed
        }).ToList();

        TasksList.ItemsSource = items;
        EmptyMessage.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var completed = items.Count(x => x.IsCompleted);
        var total = items.Count;
        ProgressText.Text = total == 0 ? "No tasks" : $"{completed} / {total} completed  ({(total > 0 ? completed * 100.0 / total : 0):0.0}%)";
        ProgressBar.Value = total > 0 ? completed * 100.0 / total : 0;
    }

    private async void Task_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.Tag is Guid id)
        {
            await _taskService.CompleteInstanceAsync(id);
            await LoadTodayAsync();
        }
    }

    private async void Task_Unchecked(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.Tag is Guid id)
        {
            await _taskService.UncompleteInstanceAsync(id);
            await LoadTodayAsync();
        }
    }

    private async void QuickAdd_Click(object sender, RoutedEventArgs e)
    {
        var title = "New Task " + DateTime.Now.ToString("HH:mm"); // Placeholder - replace with dialog in production
        if (!string.IsNullOrWhiteSpace(title))
        {
            var task = new TaskItem
            {
                Title = title.Trim(),
                Type = TaskType.OneTime,
                Deadline = DateTime.Today.AddHours(23).AddMinutes(59)
            };
            await _taskService.CreateTaskAsync(task);
            await LoadTodayAsync();
        }
    }
}

public class TodayTaskItem
{
    public Guid InstanceId { get; set; }
    public string Title { get; set; } = "";
    public bool IsCompleted { get; set; }
}
