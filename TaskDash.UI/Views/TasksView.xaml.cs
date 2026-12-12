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
    private System.Windows.Threading.DispatcherTimer? _searchTimer;
    private bool _stale = true;

    public TasksView()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppEvents.DataChanged -= OnDataChanged;
        AppEvents.DataChanged += OnDataChanged;
        if (_stale)
            await RefreshAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AppEvents.DataChanged -= OnDataChanged;
        _stale = true;
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded)
        {
            _stale = true;
            return;
        }
        await RefreshAsync();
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
            Dispatcher.BeginInvoke(Focus, System.Windows.Threading.DispatcherPriority.Loaded);
        else
            Loaded += (_, _) =>
                Dispatcher.BeginInvoke(Focus, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private async Task RefreshAsync()
    {
        var cats = (await _taskService.GetCategoriesAsync()).ToList();
        var catItems = new List<Category> { new Category { Id = Guid.Empty, Name = "All categories" } };
        catItems.AddRange(cats);
        var prevCat = FilterCategory.SelectedValue;
        FilterCategory.ItemsSource = catItems;
        if (prevCat is Guid g && catItems.Any(c => c.Id == g))
            FilterCategory.SelectedValue = g;
        else
            FilterCategory.SelectedIndex = 0;

        await ApplyServerFilterAsync();
    }

    private TaskFilter BuildFilter()
    {
        var filter = new TaskFilter
        {
            SearchText = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim(),
            Tag = string.IsNullOrWhiteSpace(FilterTag.Text) ? null : FilterTag.Text.Trim(),
            IsArchived = ShowArchived.IsChecked == true ? true : false,
            IsOverdue = FilterOverdue.IsChecked == true ? true : null
        };

        if (FilterCategory.SelectedValue is Guid catId && catId != Guid.Empty)
            filter.CategoryId = catId;

        if (FilterPriority.SelectedIndex > 0)
            filter.Priority = (Priority)(FilterPriority.SelectedIndex - 1);

        switch (FilterType.SelectedIndex)
        {
            case 1: filter.Type = TaskType.OneTime; break;
            case 2: filter.Type = TaskType.Daily; break;
            case 3: filter.Type = TaskType.CustomRecurring; break;
            case 4: filter.IsRecurring = true; break;
        }

        return filter;
    }

    private async Task ApplyServerFilterAsync()
    {
        var filter = BuildFilter();
        var tasks = (await _taskService.FilterTasksAsync(filter)).ToList();
        var rows = new List<TaskRow>();
        var today = DateTime.Today;
        var todayInstances = (await _taskService.GetInstancesForDateAsync(today)).ToList();
        var overdueInstances = (await _taskService.GetOverdueInstancesAsync()).ToList();

        foreach (var task in tasks)
        {
            var row = ToRow(task);
            try
            {
                // Prefer today's instance, else an overdue one for this task
                var inst = todayInstances.FirstOrDefault(i => i.TaskId == task.Id)
                           ?? overdueInstances.FirstOrDefault(i => i.TaskId == task.Id);

                if (inst != null)
                {
                    var done = inst.Status is Domain.Entities.CompletionStatus.Completed
                        or Domain.Entities.CompletionStatus.CompletedLate;
                    var open = !done && inst.Status != Domain.Entities.CompletionStatus.Skipped;

                    // Mutually exclusive menu actions
                    row.CanReopen = done;
                    row.CanClose = open;

                    if (done)
                    {
                        row.StatusLabel = "Done";
                        row.IsOverdue = false;
                        row.IsDueToday = false;
                    }
                    else if (inst.Status == Domain.Entities.CompletionStatus.Overdue
                             || inst.ScheduledDate.Date < today)
                    {
                        row.IsOverdue = true;
                        row.IsDueToday = false;
                        row.StatusLabel = "Overdue";
                    }
                    else if (inst.ScheduledDate.Date == today)
                    {
                        row.IsDueToday = true;
                        row.IsOverdue = false;
                        row.StatusLabel = "Due today";
                    }
                }
                else
                {
                    // No instance: Close only if deadline says due/overdue; never both
                    row.CanReopen = false;
                    // CanClose already set from deadline in ToRow; keep if open by deadline
                }
            }
            catch
            {
                row.CanReopen = false;
            }
            rows.Add(row);
        }
        TaskList.ItemsSource = rows;
        if (EmptyState != null)
            EmptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _stale = false;
    }

    private static TaskRow ToRow(TaskItem t)
    {
        var today = DateTime.Today;
        var due = t.Deadline?.Date ?? t.StartDate?.Date;
        string deadlineLabel = due?.ToString("d MMM yyyy") ?? "—";
        if (due == today) deadlineLabel = "Today";
        else if (due == today.AddDays(1)) deadlineLabel = "Tomorrow";
        else if (due == today.AddDays(-1)) deadlineLabel = "Yesterday";

        var overdue = due.HasValue && due.Value < today && !t.IsArchived;
        var dueToday = due == today && !t.IsArchived;
        string status = t.IsArchived ? "Archived"
            : overdue ? "Overdue"
            : dueToday ? "Due today"
            : "Active";

        return new TaskRow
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
            DeadlineLabel = deadlineLabel,
            StatusLabel = status,
            IsOverdue = overdue,
            IsDueToday = dueToday,
            CanClose = !t.IsArchived && (overdue || dueToday || (due.HasValue && due.Value <= today)),
            CanReopen = false,
            ArchiveVisibility = t.IsArchived ? Visibility.Collapsed : Visibility.Visible,
            RestoreVisibility = t.IsArchived ? Visibility.Visible : Visibility.Collapsed,
            Raw = t
        };
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchTimer?.Stop();
        _searchTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(280)
        };
        _searchTimer.Tick += async (_, _) =>
        {
            _searchTimer.Stop();
            await ApplyServerFilterAsync();
        };
        _searchTimer.Start();
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        await ApplyServerFilterAsync();
    }

    private async void ClearFilters_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = "";
        FilterTag.Text = "";
        FilterPriority.SelectedIndex = 0;
        FilterType.SelectedIndex = 0;
        ShowArchived.IsChecked = false;
        FilterOverdue.IsChecked = false;
        if (FilterCategory.Items.Count > 0)
            FilterCategory.SelectedIndex = 0;
        await ApplyServerFilterAsync();
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var win = new AddTaskWindow { Owner = Window.GetWindow(this) };
        if (win.ShowDialog() == true)
            await RefreshAsync();
    }

    
    private async void MoreDef_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Guid id } btn) return;
        var row = (TaskList.ItemsSource as IEnumerable<TaskRow>)?.FirstOrDefault(r => r.Id == id);
        var menu = new ContextMenu();
        try
        {
            if (System.Windows.Application.Current?.Resources["Theme.SurfaceElevated"] is System.Windows.Media.Brush bg)
                menu.Background = bg;
            if (System.Windows.Application.Current?.Resources["Theme.TextPrimary"] is System.Windows.Media.Brush fg)
                menu.Foreground = fg;
            if (System.Windows.Application.Current?.Resources["Theme.Border"] is System.Windows.Media.Brush bd)
                menu.BorderBrush = bd;
            menu.BorderThickness = new Thickness(1);
        }
        catch { }
        void Add(string h, RoutedEventHandler hnd)
        {
            var mi = new MenuItem { Header = h, Tag = id };
            mi.Click += hnd;
            menu.Items.Add(mi);
        }
        Add("Edit", Edit_Click);
        if (row is { CanClose: true })
            Add("Close", Close_Click);
        if (row is { CanReopen: true })
            Add("Reopen", Reopen_Click);
        menu.Items.Add(new Separator());
        var archived = ShowArchived.IsChecked == true;
        if (!archived)
            Add("Archive", Archive_Click);
        else
            Add("Restore", Restore_Click);
        Add("Delete", Delete_Click);
        menu.PlacementTarget = btn;
        menu.IsOpen = true;
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid id }) return;
        await _taskService.CloseTaskAsync(id);
        AppEvents.RaiseDataChanged();
        await RefreshAsync();
    }

    private async void Reopen_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid id }) return;
        await _taskService.ReopenTaskAsDueTodayAsync(id);
        AppEvents.RaiseDataChanged();
        await RefreshAsync();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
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
        if (sender is FrameworkElement { Tag: Guid id })
        {
            if (MessageBox.Show("Archive this task? Historical completions are kept.",
                    "Archive", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            await _taskService.ArchiveTaskAsync(id);
            AppEvents.RaiseDataChanged();
            await RefreshAsync();
        }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            await _taskService.RestoreTaskAsync(id);
            AppEvents.RaiseDataChanged();
            await RefreshAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid id }) return;

        var task = await _taskService.GetTaskByIdAsync(id);
        if (task == null) return;

        var isRecurring = task.Type is TaskType.Daily or TaskType.CustomRecurring;
        if (isRecurring)
        {
            var dlg = new RecurrenceScopeDialog(
                "This is a recurring task. What should be deleted?",
                isDelete: true) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() != true) return;

            // For list-level delete we don't have a specific instance;
            // ThisOccurrenceOnly is less meaningful — map to entire for safety if no instance.
            var scope = dlg.SelectedScope;
            if (scope == RecurrenceEditScope.ThisOccurrenceOnly)
                scope = RecurrenceEditScope.EntireSeries;

            var hard = scope == RecurrenceEditScope.EntireSeries &&
                       MessageBox.Show(
                           "Permanently delete the entire series and its instances?\nChoose No to archive instead.",
                           "Delete series", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

            await _taskService.DeleteRecurringAsync(id, null, scope, hardDelete: hard);
            AppEvents.RaiseDataChanged();
        }
        else
        {
            if (MessageBox.Show("Permanently delete this task and its instances?\nThis cannot be undone.",
                    "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            await _taskService.DeleteTaskAsync(id);
            AppEvents.RaiseDataChanged();
        }

        await RefreshAsync();
    }

    // ItemsControl has no SelectedItem; open via Edit / ··· menu instead.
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
    public bool IsOverdue { get; set; }
    public bool IsDueToday { get; set; }
    public bool CanClose { get; set; }
    public bool CanReopen { get; set; }
    public Visibility ArchiveVisibility { get; set; }
    public Visibility RestoreVisibility { get; set; }
    public TaskItem Raw { get; set; } = null!;
}
