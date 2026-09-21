using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class TasksView : UserControl
{
    private readonly ITaskService _taskService;
    private List<TaskRow> _all = new();

    public TasksView()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        Loaded += async (s, e) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var cats = (await _taskService.GetCategoriesAsync()).ToList();
        var catItems = new List<Category> { new Category { Id = Guid.Empty, Name = "All categories" } };
        catItems.AddRange(cats);
        FilterCategory.ItemsSource = catItems;
        FilterCategory.SelectedIndex = 0;

        var tasks = (await _taskService.GetActiveTasksAsync()).ToList();
        _all = tasks.Select(t => new TaskRow
        {
            Id = t.Id,
            Title = t.Title,
            TypeLabel = t.Type switch
            {
                TaskType.OneTime => "One-time",
                TaskType.Daily => "Daily",
                TaskType.CustomRecurring => "Custom",
                _ => t.Type.ToString()
            },
            CategoryName = t.Category?.Name ?? "—",
            PriorityLabel = t.Priority.ToString(),
            DeadlineLabel = t.Deadline?.ToString("d MMM yyyy") ?? "—",
            Raw = t
        }).ToList();

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        IEnumerable<TaskRow> q = _all;

        if (FilterType.SelectedIndex > 0)
        {
            var type = FilterType.SelectedIndex switch
            {
                1 => TaskType.OneTime,
                2 => TaskType.Daily,
                3 => TaskType.CustomRecurring,
                _ => (TaskType?)null
            };
            if (type.HasValue)
                q = q.Where(r => r.Raw.Type == type.Value);
        }

        if (FilterCategory.SelectedItem is Category cat && cat.Id != Guid.Empty)
            q = q.Where(r => r.Raw.CategoryId == cat.Id);

        TaskList.ItemsSource = q.ToList();
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_all.Count > 0) ApplyFilter();
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var win = new AddTaskWindow { Owner = Window.GetWindow(this) };
        if (win.ShowDialog() == true)
            await RefreshAsync();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid id })
        {
            var task = await _taskService.GetTaskByIdAsync(id);
            if (task == null) return;
            var win = new AddTaskWindow(task) { Owner = Window.GetWindow(this) };
            if (win.ShowDialog() == true)
                await RefreshAsync();
        }
    }

    private async void Archive_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid id })
        {
            if (MessageBox.Show("Archive this task? Historical completions are kept.",
                    "Archive", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            await _taskService.ArchiveTaskAsync(id);
            await RefreshAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid id })
        {
            if (MessageBox.Show("Permanently delete this task and its instances?\nThis cannot be undone.",
                    "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            await _taskService.DeleteTaskAsync(id);
            await RefreshAsync();
        }
    }

    private async void TaskList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (TaskList.SelectedItem is TaskRow row)
        {
            var task = await _taskService.GetTaskByIdAsync(row.Id);
            if (task == null) return;
            var win = new AddTaskWindow(task) { Owner = Window.GetWindow(this) };
            if (win.ShowDialog() == true)
                await RefreshAsync();
        }
    }
}

public class TaskRow
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string TypeLabel { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string PriorityLabel { get; set; } = "";
    public string DeadlineLabel { get; set; } = "";
    public TaskItem Raw { get; set; } = null!;
}
