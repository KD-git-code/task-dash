using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
    private readonly HashSet<Guid> _knownInstanceIds = new();
    private bool _stale = true;
    private int _loadVersion;

    public TodayView()
    {
        InitializeComponent();
        _tasks = App.Services.GetRequiredService<ITaskService>();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Re-subscribe every time the cached view re-enters the tree
        AppEvents.DataChanged -= OnDataChanged;
        AppEvents.DataChanged += OnDataChanged;
        if (_stale || _knownInstanceIds.Count == 0)
            await LoadAsync(animateNewRows: false);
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
        await LoadAsync(animateNewRows: true);
    }

    private async Task LoadAsync(bool animateNewRows = false)
    {
        var version = ++_loadVersion;
        DateHeader.Text = DateTime.Today.ToString("dddd, d MMMM");
        var today = DateTime.Today;

        await _tasks.EnsureInstancesAroundTodayAsync();
        if (version != _loadVersion) return;

        var todayInst = (await _tasks.GetInstancesForDateAsync(today)).ToList();
        var overdue = (await _tasks.GetOverdueInstancesAsync()).ToList();
        var upcoming = new List<Domain.Entities.TaskInstance>();
        for (int i = 1; i <= 7; i++)
            upcoming.AddRange(await _tasks.GetInstancesForDateAsync(today.AddDays(i)));
        if (version != _loadVersion) return;

        int done = todayInst.Count(x => x.Status is Domain.Entities.CompletionStatus.Completed
            or Domain.Entities.CompletionStatus.CompletedLate);
        int total = todayInst.Count;
        ProgressText.Text = total == 0 ? "No tasks scheduled" : $"{done} of {total} complete";
        var targetPct = total == 0 ? 0 : done * 100.0 / total;
        AnimateProgressTo(targetPct, complete: total > 0 && done == total);

        var panel = new StackPanel();
        _sectionMarkers.Clear();
        var newRows = new List<UIElement>();
        var nextIds = new HashSet<Guid>();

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
                nextIds.Add(i.Id);
                var vm = TaskRowVm.FromInstance(i);
                var row = new TaskRowControl { Vm = vm, MenuMode = TaskRowMenuMode.Stream };
                WireRow(row);

                var isNew = animateNewRows && !_knownInstanceIds.Contains(i.Id);
                if (isNew)
                {
                    row.Opacity = 0;
                    newRows.Add(row);
                }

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

        _knownInstanceIds.Clear();
        foreach (var id in nextIds)
            _knownInstanceIds.Add(id);
        _stale = false;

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

        if (newRows.Count > 0)
            await FadeInRowsAsync(newRows);
    }

    private async Task FadeInRowsAsync(IReadOnlyList<UIElement> rows)
    {
        try
        {
            var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
            foreach (var row in rows)
            {
                if (motion is { Enabled: true })
                    await motion.FadeAndTranslateAsync(row, 0, 1, 8, 0, 180);
                else
                    row.Opacity = 1;
            }
        }
        catch
        {
            foreach (var row in rows)
                row.Opacity = 1;
        }
    }

    private void AnimateProgressTo(double target, bool complete)
    {
        var from = ProgressBar.Value;
        if (Math.Abs(from - target) < 0.05)
        {
            ProgressBar.Value = target;
            if (complete) _ = CelebrateProgressCompleteAsync();
            return;
        }

        var anim = new DoubleAnimation
        {
            From = from,
            To = target,
            Duration = TimeSpan.FromMilliseconds(420),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        anim.Completed += async (_, _) =>
        {
            ProgressBar.Value = target;
            if (complete) await CelebrateProgressCompleteAsync();
        };
        ProgressBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, anim);
    }

    private async Task CelebrateProgressCompleteAsync()
    {
        try
        {
            var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
            if (motion is not { Enabled: true } || ProgressCard == null) return;

            var accent = Color.FromRgb(0xF4, 0x3F, 0x5E);
            var secondary = Color.FromRgb(0x63, 0x66, 0xF1);
            try
            {
                if (System.Windows.Application.Current?.Resources["Theme.Accent"] is SolidColorBrush a) accent = a.Color;
                if (System.Windows.Application.Current?.Resources["Theme.Secondary"] is SolidColorBrush s) secondary = s.Color;
            }
            catch { }

            // Shimmering accent wave around the progress card only (~1.6s).
            var brush = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0.5),
                EndPoint = new System.Windows.Point(1, 0.5),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 0),
                    new GradientStop(accent, 0.35),
                    new GradientStop(secondary, 0.55),
                    new GradientStop(Color.FromArgb(0, secondary.R, secondary.G, secondary.B), 1)
                }
            };
            brush.RelativeTransform = new TranslateTransform(-1, 0);

            var originalBorder = ProgressCard.BorderBrush;
            var originalThickness = ProgressCard.BorderThickness;
            ProgressCard.BorderBrush = brush;
            ProgressCard.BorderThickness = new Thickness(2);

            var slide = new DoubleAnimation
            {
                From = -1,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(1600),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            var tcs = new TaskCompletionSource();
            slide.Completed += (_, _) => tcs.TrySetResult();
            brush.RelativeTransform.BeginAnimation(TranslateTransform.XProperty, slide);
            await tcs.Task;

            ProgressCard.BorderBrush = originalBorder;
            ProgressCard.BorderThickness = originalThickness;
        }
        catch { }
    }

    private void WireRow(TaskRowControl row)
    {
        row.CompleteRequested += async vm =>
        {
            await _tasks.CompleteInstanceAsync(vm.InstanceId);
            AppEvents.RaiseDataChanged();
            try
            {
                var toasts = App.Services.GetService<TaskDash.UI.Toasts.IToastService>();
                toasts?.ShowWithUndo("Task completed", async () =>
                {
                    await _tasks.UncompleteInstanceAsync(vm.InstanceId);
                    AppEvents.RaiseDataChanged();
                });
            }
            catch { }
        };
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
            try
            {
                var toasts = App.Services.GetService<TaskDash.UI.Toasts.IToastService>();
                toasts?.ShowWithUndo("Task archived", async () =>
                {
                    await _tasks.RestoreTaskAsync(vm.TaskId);
                    AppEvents.RaiseDataChanged();
                });
            }
            catch { }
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
