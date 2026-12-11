using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Controls;
using TaskDash.UI.Models;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class TodayView : UserControl
{
    private readonly ITaskService _tasks;
    private readonly List<(double Offset, string Title, string Kind)> _sectionMarkers = new();

    public TodayView()
    {
        InitializeComponent();
        _tasks = App.Services.GetRequiredService<ITaskService>();
        Loaded += async (_, _) => await LoadAsync();
        AppEvents.DataChanged += OnDataChanged;
        Unloaded += (_, _) => AppEvents.DataChanged -= OnDataChanged;
    }

    private async void OnDataChanged()
    {
        if (IsLoaded) await LoadAsync();
    }

    private async Task LoadAsync()
    {
        DateHeader.Text = DateTime.Today.ToString("dddd, d MMMM");
        var today = DateTime.Today;

        await _tasks.EnsureInstancesAroundTodayAsync();
        var todayInst = (await _tasks.GetInstancesForDateAsync(today)).ToList();
        var overdue = (await _tasks.GetOverdueInstancesAsync()).ToList();
        var upcoming = new List<Domain.Entities.TaskInstance>();
        for (int i = 1; i <= 7; i++)
            upcoming.AddRange(await _tasks.GetInstancesForDateAsync(today.AddDays(i)));

        int done = todayInst.Count(x => x.Status is Domain.Entities.CompletionStatus.Completed
            or Domain.Entities.CompletionStatus.CompletedLate);
        int total = todayInst.Count;
        ProgressText.Text = total == 0 ? "No tasks scheduled" : $"{done} of {total} complete";
        ProgressBar.Value = total == 0 ? 0 : done * 100.0 / total;

        var panel = new StackPanel();
        _sectionMarkers.Clear();
        StreamList.Items.Clear();

        void AddHeader(string title, string kind, Brush? fg = null)
        {
            var tb = new TextBlock
            {
                Text = title,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg ?? (Brush)FindResource("Theme.TextMuted"),
                Margin = new Thickness(2, 12, 2, 6)
            };
            panel.Children.Add(tb);
            _sectionMarkers.Add((0, title, kind)); // offsets fixed after layout
        }

        void AddRows(IEnumerable<Domain.Entities.TaskInstance> list)
        {
            foreach (var i in list)
            {
                var vm = TaskRowVm.FromInstance(i);
                var row = new TaskRowControl { Vm = vm, MenuMode = TaskRowMenuMode.Stream };
                WireRow(row);
                panel.Children.Add(row);
            }
        }

        if (overdue.Count > 0)
        {
            AddHeader("OVERDUE", "overdue", (Brush)FindResource("Theme.Danger"));
            AddRows(overdue);
        }
        AddHeader("TODAY", "today");
        if (todayInst.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "No tasks for today",
                Foreground = (Brush)FindResource("Theme.TextMuted"),
                Margin = new Thickness(8, 0, 0, 8)
            });
        }
        else AddRows(todayInst);

        if (upcoming.Count > 0)
        {
            AddHeader("UPCOMING", "upcoming");
            AddRows(upcoming.OrderBy(x => x.ScheduledDate));
        }

        StreamList.Items.Clear();
        // Use ItemsControl with single child panel for scroll offset tracking
        StreamList.Items.Add(panel);

        EmptyState.Visibility = (overdue.Count + todayInst.Count + upcoming.Count) == 0
            ? Visibility.Visible : Visibility.Collapsed;

        // Capture header offsets after render
        panel.Loaded += (_, _) =>
        {
            _sectionMarkers.Clear();
            foreach (var child in panel.Children)
            {
                if (child is TextBlock { FontWeight: var fw } tb && fw == FontWeights.SemiBold)
                {
                    var transform = tb.TransformToVisual(panel);
                    var pt = transform.Transform(new System.Windows.Point(0, 0));
                    _sectionMarkers.Add((pt.Y, tb.Text, ""));
                }
            }
        };
    }

    private void WireRow(TaskRowControl row)
    {
        row.CompleteRequested += async vm => { await _tasks.CompleteInstanceAsync(vm.InstanceId); AppEvents.RaiseDataChanged(); };
        row.UncompleteRequested += async vm => { await _tasks.UncompleteInstanceAsync(vm.InstanceId); AppEvents.RaiseDataChanged(); };
        row.CloseRequested += async vm => { await _tasks.CompleteInstanceAsync(vm.InstanceId); AppEvents.RaiseDataChanged(); };
        row.ReopenRequested += async vm => { await _tasks.UncompleteInstanceAsync(vm.InstanceId); AppEvents.RaiseDataChanged(); };
        row.EditRequested += async vm =>
        {
            var task = await _tasks.GetTaskByIdAsync(vm.TaskId);
            if (task == null) return;
            var win = new AddTaskWindow(task, vm.InstanceId) { Owner = Window.GetWindow(this) };
            if (win.ShowDialog() == true) AppEvents.RaiseDataChanged();
        };
        row.ArchiveRequested += async vm =>
        {
            if (MessageBox.Show("Archive this task?", "Archive", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            await _tasks.ArchiveTaskAsync(vm.TaskId);
            AppEvents.RaiseDataChanged();
        };
        row.DeleteRequested += async vm =>
        {
            if (MessageBox.Show("Delete this task permanently?", "Delete", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            await _tasks.DeleteTaskAsync(vm.TaskId);
            AppEvents.RaiseDataChanged();
        };
    }

    private void StreamScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_sectionMarkers.Count == 0) { StickyHeader.Visibility = Visibility.Collapsed; return; }
        string current = _sectionMarkers[0].Title;
        foreach (var (off, title, _) in _sectionMarkers)
        {
            if (e.VerticalOffset + 8 >= off) current = title;
        }
        StickyHeaderText.Text = current;
        StickyHeader.Visibility = string.IsNullOrEmpty(current) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AddTask_Click(object sender, RoutedEventArgs e)
    {
        var win = new AddTaskWindow { Owner = Window.GetWindow(this) };
        if (win.ShowDialog() == true) AppEvents.RaiseDataChanged();
    }
}
