using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class TodayView : System.Windows.Controls.UserControl
{
    private readonly ITaskService _taskService;

    public TodayView()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        Loaded += async (s, e) => await RefreshAsync();
        AppEvents.DataChanged += OnDataChanged;
        Unloaded += (_, _) => AppEvents.DataChanged -= OnDataChanged;
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded) return;
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        DateHeader.Text = DateTime.Now.ToString("dddd, d MMMM yyyy");

        await _taskService.EnsureInstancesAroundTodayAsync();

        // Today
        var todayInstances = (await _taskService.GetInstancesForDateAsync(DateTime.Today)).ToList();
        var todayItems = todayInstances.Select(ToItem).ToList();
        TodayList.ItemsSource = todayItems;
        EmptyToday.Visibility = todayItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var completed = todayItems.Count(x => x.IsCompleted);
        var total = todayItems.Count;
        ProgressText.Text = total == 0
            ? "No tasks scheduled"
            : $"{completed} / {total} completed  ({(completed * 100.0 / total):0.0}%)";
        ProgressBar.Value = total > 0 ? completed * 100.0 / total : 0;

        // Overdue
        var overdue = (await _taskService.GetOverdueInstancesAsync()).ToList();
        var overdueItems = overdue.Select(i =>
        {
            var item = ToItem(i);
            item.DateLabel = i.ScheduledDate.ToString("ddd d MMM");
            return item;
        }).ToList();
        OverdueList.ItemsSource = overdueItems;
        OverdueCard.Visibility = overdueItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Upcoming (next 7 days, exclude today)
        var upcoming = (await _taskService.GetUpcomingInstancesAsync(7)).ToList();
        var upcomingItems = upcoming.Select(i => new TodayTaskItem
        {
            InstanceId = i.Id,
            Title = i.Task.Title,
            DateLabel = i.ScheduledDate.Date == DateTime.Today.AddDays(1)
                ? "Tomorrow"
                : i.ScheduledDate.ToString("ddd d MMM"),
            CategoryName = i.Task.Category?.Name
        }).ToList();
        UpcomingList.ItemsSource = upcomingItems;
        EmptyUpcoming.Visibility = upcomingItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static TodayTaskItem ToItem(TaskInstance i)
    {
        var completed = i.Status == CompletionStatus.Completed;
        return new TodayTaskItem
        {
            InstanceId = i.Id,
            Title = i.Task.Title,
            IsCompleted = completed,
            CategoryName = i.Task.Category?.Name,
            Strike = completed ? TextDecorations.Strikethrough : null
        };
    }

    private async void Task_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: Guid id })
        {
            await _taskService.CompleteInstanceAsync(id);
            AppEvents.RaiseDataChanged();
            await RefreshAsync();
        }
    }

    private async void Task_Unchecked(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: Guid id })
        {
            await _taskService.UncompleteInstanceAsync(id);
            AppEvents.RaiseDataChanged();
            await RefreshAsync();
        }
    }

    private async void AddTask_Click(object sender, RoutedEventArgs e)
    {
        var win = new AddTaskWindow { Owner = Window.GetWindow(this) };
        if (win.ShowDialog() == true)
            await RefreshAsync();
    }
}

public class TodayTaskItem
{
    public Guid InstanceId { get; set; }
    public string Title { get; set; } = "";
    public bool IsCompleted { get; set; }
    public string? CategoryName { get; set; }
    public string? DateLabel { get; set; }
    public TextDecorationCollection? Strike { get; set; }
}
