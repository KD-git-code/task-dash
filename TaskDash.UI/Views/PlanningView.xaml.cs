using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Controls;
using TaskDash.UI.Models;
using TaskDash.UI.Motion;
using TaskDash.UI.Services;
using TaskDash.UI.Toasts;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class PlanningView : UserControl
{
    private readonly IPlanningService _planning;
    private readonly ITaskService _tasks;
    private readonly IMotionService? _motion;
    private DateTime _weekStart;
    private bool _stale = true;
    private System.Windows.Point _dragStart;
    private TaskRowVm? _dragVm;
    private IReadOnlyList<Domain.Entities.TaskInstance> _lastWeekInstances = Array.Empty<Domain.Entities.TaskInstance>();
    private IReadOnlyList<Domain.Entities.TaskItem> _lastUnscheduled = Array.Empty<Domain.Entities.TaskItem>();

    public PlanningView()
    {
        InitializeComponent();
        _planning = App.Services.GetRequiredService<IPlanningService>();
        _tasks = App.Services.GetRequiredService<ITaskService>();
        _motion = App.Services.GetService<IMotionService>();
        _weekStart = StartOfWeek(DateTime.Today);
        AppEvents.DataChanged += OnDataChanged;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_stale)
            await LoadAsync();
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
        _lastWeekInstances = instances;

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
                BorderThickness = isToday ? new Thickness(1.5) : new Thickness(1),
                AllowDrop = true,
                Tag = day
            };
            WireDropTarget(card, day, isToday);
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
                    WireDragSource(row);
                    stack.Children.Add(row);
                }
            }
            card.Child = stack;
            DaysPanel.Children.Add(card);
        }

        // Unscheduled active one-time tasks (no deadline and no start date)
        var active = (await _tasks.GetActiveTasksAsync()).ToList();
        var unscheduled = active
            .Where(t => t.Type == Domain.Entities.TaskType.OneTime && !t.Deadline.HasValue && !t.StartDate.HasValue)
            .ToList();
        _lastUnscheduled = unscheduled;
        if (unscheduled.Count > 0)
        {
            var unCard = new Border
            {
                Style = (Style)FindResource("Card"),
                Margin = new Thickness(0, 6, 0, 10)
            };
            var unStack = new StackPanel();
            unStack.Children.Add(new TextBlock
            {
                Text = $"UNSCHEDULED  ({unscheduled.Count})",
                Style = (Style)FindResource("Text.Section"),
                Margin = new Thickness(0, 0, 0, 8)
            });
            foreach (var t in unscheduled)
            {
                var row = new TaskRowControl
                {
                    Vm = TaskRowVm.FromTaskDefinition(t),
                    MenuMode = TaskRowMenuMode.Stream
                };
                Wire(row);
                WireDragSource(row);
                unStack.Children.Add(row);
            }
            unCard.Child = unStack;
            DaysPanel.Children.Add(unCard);
        }

        _stale = false;
    }

    private void Wire(TaskRowControl row) => TaskRowActions.Wire(row, this, _tasks);

    private void WireDragSource(TaskRowControl row)
    {
        row.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _dragStart = e.GetPosition(null);
            _dragVm = row.Vm;
        };
        row.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragVm == null) return;
            var pos = e.GetPosition(null);
            if (Math.Abs(pos.X - _dragStart.X) > SystemParameters.MinimumHorizontalDragDistance
                || Math.Abs(pos.Y - _dragStart.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                var vm = _dragVm;
                _dragVm = null;
                DragDrop.DoDragDrop(row, new DataObject("TaskDashRowVm", vm), DragDropEffects.Move);
            }
        };
    }

    private void WireDropTarget(Border card, DateTime targetDay, bool isToday)
    {
        void ResetBorder()
        {
            card.BorderBrush = isToday ? (Brush)FindResource("Theme.Accent") : (Brush)FindResource("Theme.BorderSubtle");
            card.BorderThickness = isToday ? new Thickness(1.5) : new Thickness(1);
        }

        card.DragEnter += (_, e) =>
        {
            if (!e.Data.GetDataPresent("TaskDashRowVm")) return;
            e.Effects = DragDropEffects.Move;
            card.BorderBrush = (Brush)FindResource("Theme.Secondary");
            card.BorderThickness = new Thickness(2);
            e.Handled = true;
        };
        card.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent("TaskDashRowVm") ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        card.DragLeave += (_, _) => ResetBorder();
        card.Drop += async (_, e) =>
        {
            ResetBorder();
            if (!e.Data.GetDataPresent("TaskDashRowVm")) return;
            if (e.Data.GetData("TaskDashRowVm") is not TaskRowVm vm) return;
            e.Handled = true;

            await _tasks.RescheduleTaskAsync(vm.TaskId, vm.InstanceId == Guid.Empty ? null : vm.InstanceId, targetDay);
            App.Services.GetService<IToastService>()?.Success($"Rescheduled \"{vm.Title}\" to {targetDay:ddd d MMM}");
            AppEvents.RaiseDataChanged();
        };
    }

    private void PrintWeek_Click(object sender, RoutedEventArgs e)
    {
        WeekPlanPrinter.PrintWeek(_weekStart, _lastWeekInstances, _lastUnscheduled);
    }

    private void AddForDay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DateTime day }) return;
        new AddTaskWindow(presetDate: day) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private async void PrevWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = _weekStart.AddDays(-7);
        await LoadAnimatedAsync(direction: -1);
    }

    private async void NextWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = _weekStart.AddDays(7);
        await LoadAnimatedAsync(direction: 1);
    }

    private async void ThisWeek_Click(object sender, RoutedEventArgs e)
    {
        var target = StartOfWeek(DateTime.Today);
        var dir = target.CompareTo(_weekStart);
        _weekStart = target;
        await LoadAnimatedAsync(direction: dir);
    }

    private async Task LoadAnimatedAsync(int direction)
    {
        await LoadAsync();
        if (_motion is not { EffectiveEnabled: true }) return;

        var offset = direction == 0 ? 0.0 : direction * 22.0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(170);

        WeekHeader.BeginAnimation(OpacityProperty, new DoubleAnimation(0.3, 1.0, dur) { EasingFunction = ease });
        DaysPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1.0, dur) { EasingFunction = ease });

        if (Math.Abs(offset) > 0.1)
        {
            WeekHeaderTransform.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(offset * 0.7, 0, dur) { EasingFunction = ease });
            DaysPanelTransform.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(offset, 0, dur) { EasingFunction = ease });
        }
    }
}
