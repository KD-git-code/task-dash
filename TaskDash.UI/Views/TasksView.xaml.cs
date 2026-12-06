using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class TasksView : System.Windows.Controls.UserControl
{
    private readonly ITaskService _taskService;
    private List<TaskRow> _all = new();
    private System.Windows.Threading.DispatcherTimer? _searchTimer;

    public TasksView()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        Loaded += async (s, e) => await RefreshAsync();
    }

    public void FocusSearchBox()
    {
        void Focus()
        {
            SearchBox.Focusable = true;
            SearchBox.Focus();
            Keyboard.Focus(SearchBox);
        }

        if (IsLoaded)
        {
            Dispatcher.BeginInvoke(Focus, System.Windows.Threading.DispatcherPriority.Loaded);
        }
        else
        {
            Loaded += (_, _) =>
                Dispatcher.BeginInvoke(Focus, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private async Task RefreshAsync()
    {
        var cats = (await _taskService.GetCategoriesAsync()).ToList();
        var catItems = new List<Category> { new Category { Id = Guid.Empty, Name = "All categories" } };
        catItems.AddRange(cats);
        FilterCategory.ItemsSource = catItems;
        if (FilterCategory.SelectedIndex < 0)
            FilterCategory.SelectedIndex = 0;

        var active = (await _taskService.GetActiveTasksAsync()).ToList();
        var archived = ShowArchived.IsChecked == true
            ? (await _taskService.GetArchivedTasksAsync()).ToList()
            : new List<TaskItem>();

        _all = active.Concat(archived).Select(ToRow).ToList();
        ApplyFilter();
    }

    private static TaskRow ToRow(TaskItem t) => new()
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
        StatusLabel = t.IsArchived ? "Archived" : "Active",
        ArchiveVisibility = t.IsArchived ? Visibility.Collapsed : Visibility.Visible,
        RestoreVisibility = t.IsArchived ? Visibility.Visible : Visibility.Collapsed,
        Raw = t
    };

    private void ApplyFilter()
    {
        IEnumerable<TaskRow> q = _all;

        var search = SearchBox.Text?.Trim() ?? "";
        if (!string.IsNullOrEmpty(search))
        {
            var s = search.ToLowerInvariant();
            q = q.Where(r =>
                r.Title.ToLowerInvariant().Contains(s) ||
                r.CategoryName.ToLowerInvariant().Contains(s) ||
                (r.Raw.Notes?.ToLowerInvariant().Contains(s) ?? false));
        }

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

        if (ShowArchived.IsChecked != true)
            q = q.Where(r => !r.Raw.IsArchived);

        TaskList.ItemsSource = q.ToList();
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e)
    {
        // Archived toggle needs a reload from DB
        if (sender == ShowArchived)
            await RefreshAsync();
        else if (_all.Count > 0)
            ApplyFilter();
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_all.Count > 0) ApplyFilter();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchTimer?.Stop();
        _searchTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _searchTimer.Tick += (s, args) =>
        {
            _searchTimer.Stop();
            ApplyFilter();
        };
        _searchTimer.Start();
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

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid id })
        {
            await _taskService.RestoreTaskAsync(id);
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
    public string StatusLabel { get; set; } = "";
    public Visibility ArchiveVisibility { get; set; }
    public Visibility RestoreVisibility { get; set; }
    public TaskItem Raw { get; set; } = null!;
}
