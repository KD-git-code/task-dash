using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Controls;
using TaskDash.UI.Models;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class PlanningView : UserControl
{
    private readonly IPlanningService _planning;
    private readonly ITaskService _tasks;
    private DateTime _weekStart;
    private bool _stale = true;

    public PlanningView()
    {
        InitializeComponent();
        _planning = App.Services.GetRequiredService<IPlanningService>();
        _tasks = App.Services.GetRequiredService<ITaskService>();
        _weekStart = StartOfWeek(DateTime.Today);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppEvents.DataChanged -= OnDataChanged;
        AppEvents.DataChanged += OnDataChanged;
        if (_stale)
            await LoadAsync();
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
        await LoadAsync();
    }

    private static DateTime StartOfWeek(DateTime d)
    {
        int diff = ((int)d.DayOfWeek + 6) % 7;
        return d.Date.AddDays(-diff);
    }

    private async Task LoadAsync()
    {
        WeekHeader.Text = $"Week of {_weekStart:d MMM yyyy}";
        DaysPanel.Children.Clear();
        var end = _weekStart.AddDays(6);
        IReadOnlyList<Domain.Entities.TaskInstance> instances;
        instances = (await _planning.GetInstancesForWeekAsync(_weekStart)).ToList();

        for (int i = 0; i < 7; i++)
        {
            var day = _weekStart.AddDays(i);
            var dayInst = instances.Where(x => x.ScheduledDate.Date == day).ToList();
            var isToday = day == DateTime.Today;

            var card = new Border
            {
                Style = (Style)FindResource("Card"),
                Margin = new Thickness(0, 0, 0, 10),
                BorderBrush = isToday ? (Brush)FindResource("Theme.Accent") : (Brush)FindResource("Theme.BorderSubtle"),
                BorderThickness = isToday ? new Thickness(1.5) : new Thickness(1)
            };
            var stack = new StackPanel();
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            header.Children.Add(new TextBlock
            {
                Text = day.ToString("dddd d MMM") + (isToday ? "  ·  Today" : ""),
                FontWeight = FontWeights.SemiBold,
                FontSize = 14,
                Foreground = (Brush)FindResource("Theme.TextPrimary"),
                VerticalAlignment = VerticalAlignment.Center
            });
            var addBtn = new Button
            {
                Content = "+ New",
                Style = (Style)FindResource("BtnSecondary"),
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 12,
                Tag = day,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(addBtn, Dock.Right);
            addBtn.Click += AddForDay_Click;
            header.Children.Add(addBtn);
            stack.Children.Add(header);

            if (dayInst.Count == 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "No tasks scheduled",
                    Foreground = (Brush)FindResource("Theme.TextMuted"),
                    FontSize = 12,
                    Margin = new Thickness(0, 4, 0, 0)
                });
            }
            else
            {
                foreach (var inst in dayInst)
                {
                    var row = new TaskRowControl { Vm = TaskRowVm.FromInstance(inst), MenuMode = TaskRowMenuMode.Stream };
                    Wire(row);
                    stack.Children.Add(row);
                }
            }
            card.Child = stack;
            DaysPanel.Children.Add(card);
        }
        _stale = false;
    }

    private void Wire(TaskRowControl row)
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
            if (MessageBox.Show("Delete permanently?", "Delete", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            await _tasks.DeleteTaskAsync(vm.TaskId);
            AppEvents.RaiseDataChanged();
        };
    }

    private void AddForDay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DateTime day }) return;
        var win = new AddTaskWindow(presetDate: day) { Owner = Window.GetWindow(this) };
        if (win.ShowDialog() == true) AppEvents.RaiseDataChanged();
    }

    private async void PrevWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = _weekStart.AddDays(-7);
        await LoadAsync();
    }

    private async void NextWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = _weekStart.AddDays(7);
        await LoadAsync();
    }

    private async void ThisWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = StartOfWeek(DateTime.Today);
        await LoadAsync();
    }
}
