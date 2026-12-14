using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Controls;
using TaskDash.UI.Models;
using TaskDash.UI.Services;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class TodayView : UserControl
{
    private readonly ITaskService _tasks;
    private readonly HashSet<Guid> _knownInstanceIds = new();
    private readonly List<TaskRowControl> _renderedRows = new();
    private readonly List<TaskRowControl> _leftRows = new();
    private readonly List<TaskRowControl> _rightRows = new();
    private int _selectedIndex = -1;
    private bool _completedExpanded;
    private bool _upcomingExpanded = true;
    private bool _overdueExpanded = true;
    private bool _splitLayout;
    private bool _isTogglingLayout;
    private int _upcomingDays = 7;
    private bool _celebratedToday;
    private bool _stale = true;
    private DateTime _loadedDate = DateTime.MinValue;
    private int _loadVersion;

    public TodayView()
    {
        InitializeComponent();
        _tasks = App.Services.GetRequiredService<ITaskService>();
        AppEvents.DataChanged += OnDataChanged;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_stale || _loadedDate != DateTime.Today)
            await LoadAsync(animateNewRows: false);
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
        var upcoming = (await _tasks.GetUpcomingInstancesAsync(_upcomingDays)).ToList();
        if (version != _loadVersion) return;

        int done = todayInst.Count(x => x.Status is Domain.Entities.CompletionStatus.Completed
            or Domain.Entities.CompletionStatus.CompletedLate);
        int total = todayInst.Count;
        ProgressText.Text = total == 0 ? "No tasks scheduled" : $"{done} of {total} complete";
        var targetPct = total == 0 ? 0 : done * 100.0 / total;
        if (ProgressPercentText != null)
            ProgressPercentText.Text = total == 0 ? "" : $"{targetPct:0}%";
        if (total == 0 || done < total)
        {
            _celebratedToday = false;
            ProgressBar.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
        }
        else
        {
            ProgressBar.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "Theme.Success");
        }
        AnimateProgressTo(targetPct, complete: total > 0 && done == total && !_celebratedToday);

        _renderedRows.Clear();
        _leftRows.Clear();
        _rightRows.Clear();
        var newRows = new List<UIElement>();
        var nextIds = new HashSet<Guid>();

        void AddHeader(StackPanel target, string title, Brush? fg = null, double topMargin = 14)
        {
            var tb = new TextBlock
            {
                Text = title,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg ?? (Brush)FindResource("Theme.TextMuted"),
                Margin = new Thickness(2, topMargin, 2, 6)
            };
            target.Children.Add(tb);
        }

        void AddRows(IEnumerable<Domain.Entities.TaskInstance> list, StackPanel target, double rowOpacity = 1.0, List<TaskRowControl>? columnBucket = null)
        {
            foreach (var i in list)
            {
                nextIds.Add(i.Id);
                var vm = TaskRowVm.FromInstance(i);
                var row = new TaskRowControl { Vm = vm, MenuMode = TaskRowMenuMode.Stream };
                WireRow(row);
                _renderedRows.Add(row);
                columnBucket?.Add(row);

                var isNew = animateNewRows && !_knownInstanceIds.Contains(i.Id);
                if (isNew)
                {
                    row.Opacity = 0;
                    newRows.Add(row);
                }
                else
                {
                    row.Opacity = rowOpacity;
                }

                target.Children.Add(row);
            }
        }

        var todayOpen = todayInst
            .Where(x => x.Status is not (Domain.Entities.CompletionStatus.Completed or Domain.Entities.CompletionStatus.CompletedLate))
            .ToList();
        var todayDone = todayInst
            .Where(x => x.Status is Domain.Entities.CompletionStatus.Completed or Domain.Entities.CompletionStatus.CompletedLate)
            .ToList();

        void PopulateTodaySection(StackPanel target, double topMargin, List<TaskRowControl>? bucket = null)
        {
            AddHeader(target, todayOpen.Count > 0 ? $"TODAY  ({todayOpen.Count})" : "TODAY", topMargin: topMargin);
            if (todayOpen.Count == 0 && todayDone.Count == 0)
            {
                target.Children.Add(new TextBlock
                {
                    Text = "No tasks scheduled for today",
                    Foreground = (Brush)FindResource("Theme.TextMuted"),
                    Margin = new Thickness(6, 0, 0, 8)
                });
            }
            else if (todayOpen.Count == 0)
            {
                target.Children.Add(new TextBlock
                {
                    Text = "All tasks for today are complete!",
                    Foreground = (Brush)FindResource("Theme.Success"),
                    FontWeight = FontWeights.Medium,
                    Margin = new Thickness(6, 0, 0, 8)
                });
            }
            else
            {
                AddRows(todayOpen, target, columnBucket: bucket);
            }

            if (todayDone.Count > 0)
            {
                var completedContainer = new StackPanel
                {
                    Visibility = _completedExpanded ? Visibility.Visible : Visibility.Collapsed,
                    Margin = new Thickness(0, 4, 0, 4)
                };
                var toggleLabel = new TextBlock
                {
                    Text = (_completedExpanded ? "▾ " : "▸ ") + $"Completed today ({todayDone.Count})",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("Theme.TextMuted")
                };
                var toggleBtn = new Button
                {
                    Content = toggleLabel,
                    Style = (Style)FindResource("BtnGhost"),
                    BorderThickness = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(6, 4, 10, 4),
                    Margin = new Thickness(0, 8, 0, 2)
                };
                toggleBtn.Click += (_, _) =>
                {
                    _completedExpanded = !_completedExpanded;
                    completedContainer.Visibility = _completedExpanded ? Visibility.Visible : Visibility.Collapsed;
                    toggleLabel.Text = (_completedExpanded ? "▾ " : "▸ ") + $"Completed today ({todayDone.Count})";
                    ClampSelectionToVisible();
                };
                target.Children.Add(toggleBtn);
                AddRows(todayDone, completedContainer, rowOpacity: 0.72, columnBucket: bucket);
                target.Children.Add(completedContainer);
            }
        }

        void PopulateOverdueSection(StackPanel target, double topMargin, List<TaskRowControl>? bucket = null)
        {
            if (overdue.Count == 0) return;

            var overdueContainer = new StackPanel
            {
                Visibility = _overdueExpanded ? Visibility.Visible : Visibility.Collapsed
            };
            var overdueLabel = new TextBlock
            {
                Text = (_overdueExpanded ? "▾ " : "▸ ") + $"OVERDUE  ({overdue.Count})",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Theme.Danger")
            };
            var overdueToggle = new Button
            {
                Content = overdueLabel,
                Style = (Style)FindResource("BtnGhost"),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(4, 3, 8, 3),
                Margin = new Thickness(0, topMargin, 0, 6)
            };
            overdueToggle.Click += (_, _) =>
            {
                _overdueExpanded = !_overdueExpanded;
                overdueContainer.Visibility = _overdueExpanded ? Visibility.Visible : Visibility.Collapsed;
                overdueLabel.Text = (_overdueExpanded ? "▾ " : "▸ ") + $"OVERDUE  ({overdue.Count})";
                ClampSelectionToVisible();
            };
            target.Children.Add(overdueToggle);
            AddRows(overdue, overdueContainer, columnBucket: bucket);
            target.Children.Add(overdueContainer);
        }

        void PopulateUpcomingSection(StackPanel target, double topMargin, List<TaskRowControl>? bucket = null)
        {
            var upcomingHeaderRow = new DockPanel { Margin = new Thickness(0, topMargin, 0, 6), LastChildFill = false };
            var upcomingToggleLabel = new TextBlock
            {
                Text = (_upcomingExpanded ? "▾ " : "▸ ") + $"UPCOMING  ({upcoming.Count})",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Theme.TextMuted")
            };
            var upcomingContainer = new StackPanel
            {
                Visibility = _upcomingExpanded ? Visibility.Visible : Visibility.Collapsed
            };
            var upcomingToggleBtn = new Button
            {
                Content = upcomingToggleLabel,
                Style = (Style)FindResource("BtnGhost"),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 3, 8, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            upcomingToggleBtn.Click += (_, _) =>
            {
                _upcomingExpanded = !_upcomingExpanded;
                upcomingContainer.Visibility = _upcomingExpanded ? Visibility.Visible : Visibility.Collapsed;
                upcomingToggleLabel.Text = (_upcomingExpanded ? "▾ " : "▸ ") + $"UPCOMING  ({upcoming.Count})";
                ClampSelectionToVisible();
            };
            upcomingHeaderRow.Children.Add(upcomingToggleBtn);

            var rangeBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(rangeBar, Dock.Right);
            foreach (var (days, label) in new[] { (1, "Tomorrow"), (3, "3 days"), (7, "Week") })
            {
                var d = days;
                var active = _upcomingDays == d;
                var pill = new Button
                {
                    Content = label,
                    Style = (Style)FindResource(active ? "BtnSecondary" : "BtnGhost"),
                    Padding = new Thickness(8, 2, 8, 2),
                    FontSize = 11,
                    Margin = new Thickness(4, 0, 0, 0)
                };
                pill.Click += async (_, _) =>
                {
                    if (_upcomingDays == d) return;
                    _upcomingDays = d;
                    await LoadAsync(animateNewRows: false);
                };
                rangeBar.Children.Add(pill);
            }
            upcomingHeaderRow.Children.Add(rangeBar);
            target.Children.Add(upcomingHeaderRow);

            if (upcoming.Count == 0)
            {
                upcomingContainer.Children.Add(new TextBlock
                {
                    Text = _upcomingDays == 1 ? "Nothing scheduled for tomorrow" : $"Nothing scheduled in the next {_upcomingDays} days",
                    Foreground = (Brush)FindResource("Theme.TextMuted"),
                    FontSize = 12,
                    Margin = new Thickness(6, 0, 0, 8)
                });
            }
            else
            {
                AddRows(upcoming.OrderBy(x => x.ScheduledDate), upcomingContainer, columnBucket: bucket);
            }
            target.Children.Add(upcomingContainer);
        }

        UIElement rootContent;
        if (_splitLayout)
        {
            var splitGrid = new Grid { VerticalAlignment = VerticalAlignment.Top };
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftCol = new StackPanel { Tag = "SplitLeft" };
            PopulateTodaySection(leftCol, topMargin: 4, bucket: _leftRows);
            Grid.SetColumn(leftCol, 0);
            splitGrid.Children.Add(leftCol);

            // Auto-height divider that extends strictly to Max(leftHeight, rightHeight)
            var divider = new Border
            {
                Tag = "SplitDivider",
                Width = 1,
                Margin = new Thickness(16, 6, 16, 6),
                VerticalAlignment = VerticalAlignment.Stretch,
                RenderTransformOrigin = new System.Windows.Point(0.5, 0)
            };
            divider.SetResourceReference(Border.BackgroundProperty, "Theme.BorderSubtle");
            Grid.SetColumn(divider, 1);
            splitGrid.Children.Add(divider);

            var rightCol = new StackPanel { Tag = "SplitRight" };
            PopulateOverdueSection(rightCol, topMargin: 4, bucket: _rightRows);
            PopulateUpcomingSection(rightCol, topMargin: overdue.Count > 0 ? 14 : 4, bucket: _rightRows);
            Grid.SetColumn(rightCol, 2);
            splitGrid.Children.Add(rightCol);

            rootContent = splitGrid;
        }
        else
        {
            var panel = new StackPanel { Tag = "SingleStream" };
            PopulateOverdueSection(panel, topMargin: 6);
            PopulateTodaySection(panel, topMargin: overdue.Count > 0 ? 14 : 6);
            PopulateUpcomingSection(panel, topMargin: 14);
            rootContent = panel;
        }

        ClampSelectionToVisible();

        StreamList.Items.Clear();
        StreamList.Items.Add(rootContent);

        EmptyState.Visibility = (overdue.Count + todayInst.Count + upcoming.Count) == 0
            ? Visibility.Visible : Visibility.Collapsed;

        _knownInstanceIds.Clear();
        foreach (var id in nextIds)
            _knownInstanceIds.Add(id);
        _loadedDate = today;
        _stale = false;

        if (newRows.Count > 0)
            await FadeInRowsAsync(newRows);
    }

    private async void LayoutSingle_Click(object sender, RoutedEventArgs e)
    {
        if (!_splitLayout || _isTogglingLayout) return;
        await ToggleLayoutAnimatedAsync(toSplit: false);
    }

    private async void LayoutSplit_Click(object sender, RoutedEventArgs e)
    {
        if (_splitLayout || _isTogglingLayout) return;
        await ToggleLayoutAnimatedAsync(toSplit: true);
    }

    private async Task ToggleLayoutAnimatedAsync(bool toSplit)
    {
        _isTogglingLayout = true;
        try
        {
            var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
            var animate = motion is { EffectiveEnabled: true };

            LayoutSingleBtn.Style = (Style)FindResource(toSplit ? "BtnGhost" : "BtnSecondary");
            LayoutSplitBtn.Style = (Style)FindResource(toSplit ? "BtnSecondary" : "BtnGhost");

            // Phase 1: Exit choreography on current layout
            if (animate && StreamList.Items.Count > 0 && StreamList.Items[0] is FrameworkElement current)
            {
                if (toSplit)
                {
                    // Single -> Split: tasks subtly shorten/compress horizontally before divider appears
                    var scale = new ScaleTransform(1.0, 1.0);
                    current.RenderTransform = scale;
                    current.RenderTransformOrigin = new System.Windows.Point(0, 0.5);
                    var sx = new DoubleAnimation(1.0, 0.94, TimeSpan.FromMilliseconds(105))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    };
                    var op = new DoubleAnimation(1.0, 0.45, TimeSpan.FromMilliseconds(105));
                    scale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                    current.BeginAnimation(OpacityProperty, op);
                    await Task.Delay(110);
                }
                else if (current is Grid splitGrid)
                {
                    // Split -> Single: right column slides back & divider retracts
                    var divider = splitGrid.Children.OfType<FrameworkElement>().FirstOrDefault(c => (string?)c.Tag == "SplitDivider");
                    var right = splitGrid.Children.OfType<FrameworkElement>().FirstOrDefault(c => (string?)c.Tag == "SplitRight");
                    var dur = TimeSpan.FromMilliseconds(110);
                    if (divider != null)
                    {
                        var ds = new ScaleTransform(1, 1);
                        divider.RenderTransform = ds;
                        ds.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0, dur));
                        divider.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, dur));
                    }
                    if (right != null)
                    {
                        var rt = new TranslateTransform(0, 0);
                        right.RenderTransform = rt;
                        rt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, -24, dur));
                        right.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.15, dur));
                    }
                    await Task.Delay(115);
                }
            }

            _splitLayout = toSplit;
            await LoadAsync(animateNewRows: false);

            // Phase 2: Enter choreography on new layout
            if (animate && StreamList.Items.Count > 0 && StreamList.Items[0] is FrameworkElement next)
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                if (toSplit && next is Grid nextGrid)
                {
                    var left = nextGrid.Children.OfType<FrameworkElement>().FirstOrDefault(c => (string?)c.Tag == "SplitLeft");
                    var divider = nextGrid.Children.OfType<FrameworkElement>().FirstOrDefault(c => (string?)c.Tag == "SplitDivider");
                    var right = nextGrid.Children.OfType<FrameworkElement>().FirstOrDefault(c => (string?)c.Tag == "SplitRight");

                    if (left != null)
                    {
                        left.Opacity = 0.55;
                        left.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
                    }
                    if (divider != null)
                    {
                        var ds = new ScaleTransform(1, 0);
                        divider.RenderTransform = ds;
                        divider.Opacity = 0;
                        ds.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
                        divider.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
                    }
                    if (right != null)
                    {
                        var rt = new TranslateTransform(-26, 0);
                        right.RenderTransform = rt;
                        right.Opacity = 0;
                        rt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-26, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
                        right.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
                    }
                }
                else
                {
                    var tt = new TranslateTransform(0, 8);
                    next.RenderTransform = tt;
                    next.Opacity = 0.4;
                    tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
                    next.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
                }
            }
        }
        finally
        {
            _isTogglingLayout = false;
        }
    }

    private async Task FadeInRowsAsync(IReadOnlyList<UIElement> rows)
    {
        try
        {
            var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
            foreach (var row in rows)
            {
                if (motion is { EffectiveEnabled: true })
                    await motion.FadeAndTranslateAsync(row, 0, 1, 8, 0, 160);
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
        var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
        var from = ProgressBar.Value;
        if (motion is { EffectiveEnabled: false } || Math.Abs(from - target) < 0.05)
        {
            ProgressBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
            ProgressBar.Value = target;
            if (complete) _ = CelebrateProgressCompleteAsync();
            return;
        }

        var anim = new DoubleAnimation
        {
            From = from,
            To = target,
            Duration = TimeSpan.FromMilliseconds(360),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        anim.Completed += async (_, _) =>
        {
            ProgressBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
            ProgressBar.Value = target;
            if (complete) await CelebrateProgressCompleteAsync();
        };
        ProgressBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, anim);
    }

    private async Task CelebrateProgressCompleteAsync()
    {
        if (_celebratedToday) return;
        _celebratedToday = true;

        try
        {
            var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
            if (motion is not { EffectiveEnabled: true } || ProgressCard == null) return;

            var success = Color.FromRgb(0x22, 0xC5, 0x5E);
            var accent = Color.FromRgb(0xF4, 0x3F, 0x5E);
            try
            {
                if (System.Windows.Application.Current?.Resources["Theme.Success"] is SolidColorBrush ok) success = ok.Color;
                if (System.Windows.Application.Current?.Resources["Theme.Accent"] is SolidColorBrush a) accent = a.Color;
            }
            catch { }

            // 1. Subtle tactile scale pulse on ProgressCard (1.0 -> 1.014 -> 1.0)
            var scale = new ScaleTransform(1.0, 1.0);
            ProgressCard.RenderTransform = scale;
            ProgressCard.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            var pulseAnim = new DoubleAnimation
            {
                From = 1.0,
                To = 1.014,
                Duration = TimeSpan.FromMilliseconds(180),
                AutoReverse = true,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, pulseAnim);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, pulseAnim);

            // 2. Smooth translucent sheen + border glow sweep across ProgressCard
            var borderBrush = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0.5),
                EndPoint = new System.Windows.Point(1, 0.5),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(40, success.R, success.G, success.B), 0.0),
                    new GradientStop(success, 0.42),
                    new GradientStop(accent, 0.58),
                    new GradientStop(Color.FromArgb(40, success.R, success.G, success.B), 1.0)
                }
            };
            borderBrush.RelativeTransform = new TranslateTransform(-1, 0);

            var bgTint = new SolidColorBrush(Color.FromArgb(26, success.R, success.G, success.B));
            var baseBg = System.Windows.Application.Current?.Resources["Theme.Surface"] as SolidColorBrush;
            if (baseBg != null)
            {
                var mixed = Color.FromRgb(
                    (byte)(baseBg.Color.R + (success.R - baseBg.Color.R) * 0.10),
                    (byte)(baseBg.Color.G + (success.G - baseBg.Color.G) * 0.10),
                    (byte)(baseBg.Color.B + (success.B - baseBg.Color.B) * 0.10));
                bgTint = new SolidColorBrush(baseBg.Color);
                ProgressCard.Background = bgTint;
                bgTint.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation
                {
                    To = mixed,
                    Duration = TimeSpan.FromMilliseconds(320),
                    AutoReverse = true,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                });
            }

            ProgressCard.BorderBrush = borderBrush;
            ProgressCard.BorderThickness = new Thickness(1.5);

            var slide = new DoubleAnimation
            {
                From = -1,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(950),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            var tcs = new TaskCompletionSource();
            slide.Completed += (_, _) => tcs.TrySetResult();
            borderBrush.RelativeTransform.BeginAnimation(TranslateTransform.XProperty, slide);
            await tcs.Task;

            // Clear local values so DynamicResource Card style stays live on theme switches
            ProgressCard.ClearValue(Border.BorderBrushProperty);
            ProgressCard.ClearValue(Border.BorderThicknessProperty);
            ProgressCard.ClearValue(Border.BackgroundProperty);
            ProgressCard.RenderTransform = Transform.Identity;
        }
        catch { }
    }

    private List<TaskRowControl> GetVisibleRows() =>
        _renderedRows.Where(r => r.IsVisible).ToList();

    private void ClampSelectionToVisible()
    {
        var visible = GetVisibleRows();
        if (_selectedIndex >= visible.Count)
            _selectedIndex = visible.Count - 1;
        UpdateSelectionVisual();
    }

    private void UpdateSelectionVisual()
    {
        var visible = GetVisibleRows();
        var selectedRow = (_selectedIndex >= 0 && _selectedIndex < visible.Count) ? visible[_selectedIndex] : null;
        foreach (var r in _renderedRows)
            r.SetSelected(ReferenceEquals(r, selectedRow));
    }

    public bool HandleKeyDown(System.Windows.Input.Key key)
    {
        var visible = GetVisibleRows();
        if (visible.Count == 0) return false;

        switch (key)
        {
            case System.Windows.Input.Key.Right:
            {
                // Guardrail: Left/Right disabled in Single/List view
                if (!_splitLayout) return false;
                var leftVis = _leftRows.Where(r => r.IsVisible).ToList();
                var rightVis = _rightRows.Where(r => r.IsVisible).ToList();
                if (rightVis.Count == 0) return true;

                var current = (_selectedIndex >= 0 && _selectedIndex < visible.Count) ? visible[_selectedIndex] : null;
                var leftIdx = current != null ? leftVis.IndexOf(current) : 0;
                var target = leftIdx >= 0
                    ? rightVis[Math.Min(leftIdx, rightVis.Count - 1)]
                    : (current != null && rightVis.Contains(current) ? current : rightVis[0]);
                _selectedIndex = visible.IndexOf(target);
                UpdateSelectionVisual();
                target.BringIntoView();
                return true;
            }

            case System.Windows.Input.Key.Left:
            {
                // Guardrail: Left/Right disabled in Single/List view
                if (!_splitLayout) return false;
                var leftVis = _leftRows.Where(r => r.IsVisible).ToList();
                var rightVis = _rightRows.Where(r => r.IsVisible).ToList();
                if (leftVis.Count == 0) return true;

                var current = (_selectedIndex >= 0 && _selectedIndex < visible.Count) ? visible[_selectedIndex] : null;
                var rightIdx = current != null ? rightVis.IndexOf(current) : 0;
                var target = rightIdx >= 0
                    ? leftVis[Math.Min(rightIdx, leftVis.Count - 1)]
                    : (current != null && leftVis.Contains(current) ? current : leftVis[0]);
                _selectedIndex = visible.IndexOf(target);
                UpdateSelectionVisual();
                target.BringIntoView();
                return true;
            }

            case System.Windows.Input.Key.Down:
            {
                if (_splitLayout && _selectedIndex >= 0 && _selectedIndex < visible.Count)
                {
                    var current = visible[_selectedIndex];
                    var col = _leftRows.Contains(current)
                        ? _leftRows.Where(r => r.IsVisible).ToList()
                        : _rightRows.Where(r => r.IsVisible).ToList();
                    var idx = col.IndexOf(current);
                    if (idx >= 0)
                    {
                        var next = col[Math.Min(col.Count - 1, idx + 1)];
                        _selectedIndex = visible.IndexOf(next);
                        UpdateSelectionVisual();
                        next.BringIntoView();
                        return true;
                    }
                }
                _selectedIndex = Math.Min(visible.Count - 1, _selectedIndex + 1);
                UpdateSelectionVisual();
                visible[_selectedIndex].BringIntoView();
                return true;
            }

            case System.Windows.Input.Key.Up:
            {
                if (_splitLayout && _selectedIndex >= 0 && _selectedIndex < visible.Count)
                {
                    var current = visible[_selectedIndex];
                    var col = _leftRows.Contains(current)
                        ? _leftRows.Where(r => r.IsVisible).ToList()
                        : _rightRows.Where(r => r.IsVisible).ToList();
                    var idx = col.IndexOf(current);
                    if (idx >= 0)
                    {
                        var prev = col[Math.Max(0, idx - 1)];
                        _selectedIndex = visible.IndexOf(prev);
                        UpdateSelectionVisual();
                        prev.BringIntoView();
                        return true;
                    }
                }
                _selectedIndex = _selectedIndex <= 0 ? 0 : _selectedIndex - 1;
                UpdateSelectionVisual();
                visible[_selectedIndex].BringIntoView();
                return true;
            }

            case System.Windows.Input.Key.Space when _selectedIndex >= 0 && _selectedIndex < visible.Count:
            {
                var vm = visible[_selectedIndex].Vm;
                if (vm != null && vm.InstanceId != Guid.Empty)
                {
                    _ = ToggleSelectedCompleteAsync(vm);
                    return true;
                }
                return false;
            }

            case System.Windows.Input.Key.E when _selectedIndex >= 0 && _selectedIndex < visible.Count:
            {
                var vm = visible[_selectedIndex].Vm;
                if (vm != null)
                {
                    _ = EditSelectedAsync(vm);
                    return true;
                }
                return false;
            }

            case System.Windows.Input.Key.Enter when _selectedIndex >= 0 && _selectedIndex < visible.Count:
            {
                var vm = visible[_selectedIndex].Vm;
                if (vm != null && System.Windows.Application.Current?.MainWindow is MainWindow mw)
                {
                    mw.OpenInspector(vm.TaskId, vm.InstanceId);
                    return true;
                }
                return false;
            }
        }

        return false;
    }

    private async Task ToggleSelectedCompleteAsync(TaskRowVm vm)
    {
        if (vm.IsCompleted)
            await _tasks.UncompleteInstanceAsync(vm.InstanceId);
        else
            await _tasks.CompleteInstanceAsync(vm.InstanceId);
        AppEvents.RaiseDataChanged();
    }

    private async Task EditSelectedAsync(TaskRowVm vm)
    {
        var task = await _tasks.GetTaskByIdAsync(vm.TaskId);
        if (task == null) return;
        new AddTaskWindow(task, vm.InstanceId) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void WireRow(TaskRowControl row) => TaskRowActions.Wire(row, this, _tasks);

    private void AddTask_Click(object sender, RoutedEventArgs e)
    {
        new AddTaskWindow { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void QuickAddBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var raw = QuickAddBox.Text ?? "";
        var hasText = !string.IsNullOrWhiteSpace(raw);
        QuickAddPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        QuickAddSubmitBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;

        QuickAddPreviewPanel.Children.Clear();
        if (!hasText)
        {
            QuickAddPreviewPanel.Visibility = Visibility.Collapsed;
            return;
        }

        var parsed = Application.Services.QuickAddParser.Parse(raw);
        void AddChip(string text, string brushKey = "Theme.SurfaceElevated")
        {
            var chip = new Border
            {
                Background = (Brush)FindResource(brushKey),
                BorderBrush = (Brush)FindResource("Theme.BorderSubtle"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 6, 2),
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 11,
                    Foreground = (Brush)FindResource("Theme.TextSecondary")
                }
            };
            QuickAddPreviewPanel.Children.Add(chip);
        }

        if (parsed.Deadline.HasValue)
            AddChip($"Due: {parsed.Deadline.Value:ddd d MMM HH:mm}");
        if (parsed.Priority != Domain.Entities.Priority.Normal)
            AddChip($"Priority: {parsed.Priority}");
        if (parsed.EstimatedMinutes is > 0)
            AddChip($"~{parsed.EstimatedMinutes}m");
        foreach (var h in parsed.HashTokens)
            AddChip("#" + h);

        QuickAddPreviewPanel.Visibility = QuickAddPreviewPanel.Children.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void QuickAddBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            e.Handled = true;
            await SubmitQuickAddAsync();
        }
        else if (e.Key == System.Windows.Input.Key.Escape)
        {
            QuickAddBox.Text = "";
            System.Windows.Input.Keyboard.ClearFocus();
            e.Handled = true;
        }
    }

    private async void QuickAddSubmit_Click(object sender, RoutedEventArgs e)
    {
        await SubmitQuickAddAsync();
    }

    private async Task SubmitQuickAddAsync()
    {
        var raw = QuickAddBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;

        var parsed = Application.Services.QuickAddParser.Parse(raw);
        if (string.IsNullOrWhiteSpace(parsed.Title)) return;

        Guid? matchedCatId = null;
        var extraTags = new List<string>();
        if (parsed.HashTokens.Count > 0)
        {
            var cats = (await _tasks.GetCategoriesAsync()).ToList();
            foreach (var token in parsed.HashTokens)
            {
                var cat = cats.FirstOrDefault(c => string.Equals(c.Name, token, StringComparison.OrdinalIgnoreCase));
                if (cat != null && !matchedCatId.HasValue)
                    matchedCatId = cat.Id;
                else
                    extraTags.Add(token);
            }
        }

        var res = await _tasks.CreateFromWriteAsync(new Application.Models.TaskWriteRequest
        {
            Title = parsed.Title,
            Type = Domain.Entities.TaskType.OneTime,
            Priority = parsed.Priority,
            CategoryId = matchedCatId,
            Deadline = parsed.Deadline ?? DateTime.Today.AddHours(21),
            EstimatedMinutes = parsed.EstimatedMinutes,
            TagsText = extraTags.Count > 0 ? string.Join(", ", extraTags) : null
        });

        if (res.Succeeded)
        {
            QuickAddBox.Text = "";
            App.Services.GetService<Toasts.IToastService>()?.Success($"Added \"{parsed.Title}\"");
            AppEvents.RaiseDataChanged();
        }
    }
}
