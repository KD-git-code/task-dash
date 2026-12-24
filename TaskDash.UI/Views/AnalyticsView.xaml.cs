using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Motion;
using TaskDash.UI.Themes;
using TaskDash.UI.Toasts;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class AnalyticsView : UserControl
{
    private readonly IAnalyticsService _analytics;
    private readonly IMotionService? _motion;
    private bool _stale = true;

    // Trend chart state
    private int _trendDays = 30;
    private int _trendOffsetDays;

    // Recurring streaks state
    private List<RecurringStreakItem> _allRecurringStreaks = new();
    private List<Guid> _pinnedStreakIds = new();
    private Guid _selectedStreakTaskId;
    private static readonly string PinnedStreaksPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TaskDash", "pinned-streaks.json");

    public AnalyticsView()
    {
        InitializeComponent();
        _analytics = App.Services.GetRequiredService<IAnalyticsService>();
        _motion = App.Services.GetService<IMotionService>();
        _pinnedStreakIds = LoadPinnedStreakIds();
        AppEvents.DataChanged += OnDataChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_stale)
            await LoadAsync();
    }

    private async void OnThemeChanged(ThemePalette _)
    {
        if (!IsLoaded)
        {
            _stale = true;
            return;
        }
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

    private async Task LoadAsync()
    {
        var to = DateTime.Today;
        var from = to.AddDays(-29);

        var summary = await _analytics.GetSummaryAsync(from, to);
        var streaks = await _analytics.GetRecurringStreaksAsync();
        _allRecurringStreaks = streaks.ToList();

        var hasData = summary.TasksScheduled > 0 || _allRecurringStreaks.Count > 0;
        if (EmptyState != null)
            EmptyState.Visibility = hasData ? Visibility.Collapsed : Visibility.Visible;
        if (ChartsContainer != null)
            ChartsContainer.Visibility = hasData ? Visibility.Visible : Visibility.Collapsed;

        if (!hasData)
        {
            _stale = false;
            return;
        }

        var animSpeed = _motion is { EffectiveEnabled: false }
            ? TimeSpan.Zero
            : TimeSpan.FromMilliseconds(320);
        TrendChart.AnimationsSpeed = animSpeed;
        StatusChart.AnimationsSpeed = animSpeed;
        WeekdayChart.AnimationsSpeed = animSpeed;

        var status = await _analytics.GetStatusDistributionAsync(from, to);
        var weekdays = await _analytics.GetWeekdayProductivityAsync(from, to);
        var insights = await _analytics.GetInsightsAsync(30);

        KpiCompleted.Text = summary.TasksCompleted.ToString();
        KpiDelta.Text = insights.PeriodCompletedDeltaPercent is double dp
            ? $"{(dp >= 0 ? "+" : "")}{dp:0}% vs prev 30d"
            : $"Prev 30d: {insights.PreviousPeriodCompleted}";
        KpiRate.Text = $"{summary.CompletionRate:0}%";
        KpiPrevRate.Text = $"Prev 30d: {insights.PreviousPeriodRate:0}%";
        KpiDailyAvg.Text = (summary.TasksCompleted / 30.0).ToString("0.0");
        KpiBusiest.Text = insights.BusiestWeekdayName != "—"
            ? $"Busiest: {insights.BusiestWeekdayName} ({insights.BusiestWeekdayAverage:0.0}/d)"
            : "No busiest day yet";
        KpiStreak.Text = $"{insights.CurrentStreakDays}d";
        KpiBestStreak.Text = $"Best: {insights.BestStreakDays}d";

        var fm = insights.TotalFocusMinutes;
        KpiFocusTime.Text = fm >= 60 ? $"{fm / 60}h {fm % 60}m" : $"{fm}m";
        if (insights.FocusSessionCount == 0)
        {
            KpiFocusSub.Text = "No sessions logged";
        }
        else if (insights.EstimationBiasPercent is double bias)
        {
            KpiFocusSub.Text = $"{insights.FocusSessionCount} logged · {(bias >= 0 ? "+" : "")}{bias:0}% vs est.";
        }
        else
        {
            KpiFocusSub.Text = $"{insights.FocusSessionCount} task(s) logged";
        }

        await LoadTrendChartAsync(slideDirection: 0);

        // Task status stacked row
        StatusChart.Series = new ISeries[]
        {
            new StackedRowSeries<double>
            {
                Values = new double[] { status.Completed },
                Name = "Completed",
                Fill = new SolidColorPaint(ThemeSkia("Theme.Success", SKColors.MediumSeaGreen)),
                MaxBarWidth = 28
            },
            new StackedRowSeries<double>
            {
                Values = new double[] { status.Pending },
                Name = "Pending",
                Fill = new SolidColorPaint(ThemeSkia("Theme.Secondary", SKColors.SlateBlue)),
                MaxBarWidth = 28
            },
            new StackedRowSeries<double>
            {
                Values = new double[] { status.Overdue },
                Name = "Overdue",
                Fill = new SolidColorPaint(ThemeSkia("Theme.Danger", SKColors.IndianRed)),
                MaxBarWidth = 28
            },
            new StackedRowSeries<double>
            {
                Values = new double[] { status.Skipped },
                Name = "Skipped",
                Fill = new SolidColorPaint(ThemeSkia("Theme.TextMuted", SKColors.Gray)),
                MaxBarWidth = 28
            }
        };
        StatusChart.XAxes = new[]
        {
            new Axis
            {
                MinLimit = 0,
                LabelsPaint = new SolidColorPaint(ThemeSkia("Theme.TextMuted", SKColors.Gray))
            }
        };
        StatusChart.YAxes = new[]
        {
            new Axis
            {
                Labels = new[] { $"All ({status.Total})" },
                LabelsPaint = new SolidColorPaint(ThemeSkia("Theme.TextSecondary", SKColors.LightGray))
            }
        };
        StatusChart.LegendPosition = LiveChartsCore.Measure.LegendPosition.Bottom;
        StatusChart.LegendTextPaint = new SolidColorPaint(ThemeSkia("Theme.TextSecondary", SKColors.LightGray));

        var bar = ThemeSkia("Theme.Accent", SKColors.OrangeRed);
        WeekdayChart.Series = new ISeries[]
        {
            new ColumnSeries<double>
            {
                Values = weekdays.Select(w => w.AverageCompleted).ToArray(),
                Name = "Avg completed",
                Fill = new SolidColorPaint(new SKColor(bar.Red, bar.Green, bar.Blue, 180)),
                MaxBarWidth = 32
            }
        };
        WeekdayChart.XAxes = new[]
        {
            new Axis
            {
                Labels = weekdays.Select(w => w.WeekdayName).ToArray(),
                LabelsPaint = new SolidColorPaint(ThemeSkia("Theme.TextMuted", SKColors.Gray)),
                SeparatorsPaint = null
            }
        };
        WeekdayChart.YAxes = new[]
        {
            new Axis
            {
                MinLimit = 0,
                LabelsPaint = new SolidColorPaint(ThemeSkia("Theme.TextMuted", SKColors.Gray)),
                SeparatorsPaint = new SolidColorPaint(ThemeSkia("Theme.BorderSubtle", new SKColor(60, 60, 70))) { StrokeThickness = 1 }
            }
        };

        RenderRecurringStreakTable();
        _stale = false;
    }

    private async Task LoadTrendChartAsync(int slideDirection)
    {
        var to = DateTime.Today.AddDays(-_trendOffsetDays);
        var from = to.AddDays(-(_trendDays - 1));
        var daily = await _analytics.GetDailyStatsAsync(from, to);

        TrendRangeLabel.Text = $"{from:d MMM} – {to:d MMM yyyy}";
        PeriodBadgeText.Text = _trendOffsetDays == 0
            ? $"Last {_trendDays} days"
            : $"{from:d MMM} – {to:d MMM}";
        TrendNextBtn.IsEnabled = _trendOffsetDays > 0;
        UpdateDayPillStyles();

        var accent = ThemeSkia("Theme.Secondary", SKColors.CornflowerBlue);
        var accentSoft = new SKColor(accent.Red, accent.Green, accent.Blue, 80);
        var surfaceColor = ThemeSkia("Theme.Surface", SKColors.White);

        TrendChart.Series = new ISeries[]
        {
            new LineSeries<int>
            {
                Values = daily.Select(d => d.Completed).ToArray(),
                Name = "Completed",
                GeometrySize = _trendDays > 45 ? 4 : 8,
                LineSmoothness = 0.55,
                Stroke = new SolidColorPaint(accent, 3),
                GeometryStroke = new SolidColorPaint(accent, 2),
                GeometryFill = new SolidColorPaint(surfaceColor),
                Fill = new SolidColorPaint(accentSoft)
            }
        };
        TrendChart.XAxes = new[]
        {
            new Axis
            {
                Labels = daily.Select(d => _trendDays <= 14 ? d.Date.ToString("ddd d") : d.Date.ToString("d MMM")).ToArray(),
                LabelsPaint = new SolidColorPaint(ThemeSkia("Theme.TextMuted", SKColors.Gray)),
                TextSize = 11,
                SeparatorsPaint = null
            }
        };
        TrendChart.YAxes = new[]
        {
            new Axis
            {
                MinLimit = 0,
                LabelsPaint = new SolidColorPaint(ThemeSkia("Theme.TextMuted", SKColors.Gray)),
                SeparatorsPaint = new SolidColorPaint(ThemeSkia("Theme.BorderSubtle", new SKColor(60, 60, 70))) { StrokeThickness = 1 }
            }
        };

        if (slideDirection != 0 && _motion is { EffectiveEnabled: true })
        {
            var offset = slideDirection * 28.0;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(210);
            TrendChartTransform.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(offset, 0, dur) { EasingFunction = ease });
            TrendChart.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0.35, 1.0, dur) { EasingFunction = ease });
        }
    }

    private void UpdateDayPillStyles()
    {
        var active = (Style)FindResource("BtnSecondary");
        var ghost = (Style)FindResource("BtnGhost");
        Days7Btn.Style = _trendDays == 7 ? active : ghost;
        Days14Btn.Style = _trendDays == 14 ? active : ghost;
        Days30Btn.Style = _trendDays == 30 ? active : ghost;
        Days60Btn.Style = _trendDays == 60 ? active : ghost;
        Days90Btn.Style = _trendDays == 90 ? active : ghost;
    }

    private async void TrendPrev_Click(object sender, RoutedEventArgs e)
    {
        _trendOffsetDays += _trendDays;
        await LoadTrendChartAsync(slideDirection: -1);
    }

    private async void TrendNext_Click(object sender, RoutedEventArgs e)
    {
        _trendOffsetDays = Math.Max(0, _trendOffsetDays - _trendDays);
        await LoadTrendChartAsync(slideDirection: 1);
    }

    private async void TrendDays_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && int.TryParse(b.Tag as string, out var days) && days != _trendDays)
        {
            _trendDays = days;
            await LoadTrendChartAsync(slideDirection: 0);
        }
    }

    private void OpenFullscreenTrend_Click(object sender, RoutedEventArgs e)
    {
        var win = new AnalyticsTrendWindow(_analytics, Math.Max(_trendDays, 60), _trendOffsetDays)
        {
            Owner = Window.GetWindow(this)
        };
        win.ShowDialog();
    }

    private void TrendResizer_DragDelta(object sender, DragDeltaEventArgs e)
    {
        var maxH = Math.Max(420, ActualHeight * 0.65);
        TrendCard.Height = Math.Clamp(TrendCard.Height + e.VerticalChange, 230, maxH);
    }

    private void BottomChartsResizer_DragDelta(object sender, DragDeltaEventArgs e)
    {
        var maxH = Math.Max(310, ActualHeight * 0.38);
        BottomChartsGrid.Height = Math.Clamp(BottomChartsGrid.Height + e.VerticalChange, 200, maxH);
    }

    private void StreakSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        StreakSearchPlaceholder.Visibility = string.IsNullOrEmpty(StreakSearchBox.Text)
            ? Visibility.Visible : Visibility.Collapsed;
        RenderRecurringStreakTable();
    }

    private void RenderRecurringStreakTable()
    {
        StreakTableRows.Children.Clear();
        var query = StreakSearchBox.Text?.Trim() ?? "";
        var searching = !string.IsNullOrEmpty(query);

        // Hide Pin column while searching per spec
        PinColDef.Width = searching ? new GridLength(0) : new GridLength(74);
        PinColHeader.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;

        List<RecurringStreakItem> display;
        if (searching)
        {
            display = _allRecurringStreaks
                .Where(x => x.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                         || x.CategoryName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(5)
                .ToList();
        }
        else
        {
            var pinnedSet = _pinnedStreakIds.ToHashSet();
            var pinned = _allRecurringStreaks.Where(x => pinnedSet.Contains(x.TaskId)).Take(5).ToList();
            var unpinned = _allRecurringStreaks.Where(x => !pinnedSet.Contains(x.TaskId));
            display = pinned.Concat(unpinned).Take(5).ToList();
        }

        StreakSubtitleText.Text = _allRecurringStreaks.Count <= 5
            ? $"{_allRecurringStreaks.Count} recurring routine(s) · click a row to inspect"
            : searching
                ? $"Showing {display.Count} match(es) of {_allRecurringStreaks.Count} recurring routines (pins hidden while searching)"
                : $"Showing top 5 of {_allRecurringStreaks.Count} recurring routines · search to find more or pin up to 5";

        if (display.Count == 0)
        {
            StreakEmptyText.Text = _allRecurringStreaks.Count == 0
                ? "No recurring tasks yet. Create a daily or weekly recurring task to track its streak."
                : "No recurring tasks match your search.";
            StreakEmptyText.Visibility = Visibility.Visible;
            return;
        }
        StreakEmptyText.Visibility = Visibility.Collapsed;

        foreach (var item in display)
            StreakTableRows.Children.Add(BuildStreakRow(item, searching));
    }

    private Border BuildStreakRow(RecurringStreakItem item, bool searching)
    {
        var isPinned = _pinnedStreakIds.Contains(item.TaskId);
        var isSelected = _selectedStreakTaskId == item.TaskId;

        var row = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 4),
            Cursor = Cursors.Hand,
            BorderThickness = new Thickness(1)
        };
        row.SetResourceReference(Border.BackgroundProperty, isSelected ? "Theme.SurfaceElevated" : "Theme.SurfaceSunken");
        row.SetResourceReference(Border.BorderBrushProperty, isSelected ? "Theme.Accent" : "Theme.BorderSubtle");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = searching ? new GridLength(0) : new GridLength(74) });

        var titleText = new TextBlock
        {
            Text = item.Title,
            FontWeight = FontWeights.Medium,
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleText.SetResourceReference(TextBlock.ForegroundProperty, "Theme.TextPrimary");
        Grid.SetColumn(titleText, 0);
        grid.Children.Add(titleText);

        var catText = new TextBlock
        {
            Text = item.CategoryName,
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        catText.SetResourceReference(TextBlock.ForegroundProperty, "Theme.TextSecondary");
        Grid.SetColumn(catText, 1);
        grid.Children.Add(catText);

        var streakText = new TextBlock
        {
            Text = $"{item.CurrentStreak}d",
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        streakText.SetResourceReference(TextBlock.ForegroundProperty, item.CurrentStreak > 0 ? "Theme.Accent" : "Theme.TextMuted");
        Grid.SetColumn(streakText, 2);
        grid.Children.Add(streakText);

        var bestText = new TextBlock
        {
            Text = $"{item.BestStreak}d",
            FontSize = 12.5,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        bestText.SetResourceReference(TextBlock.ForegroundProperty, "Theme.TextSecondary");
        Grid.SetColumn(bestText, 3);
        grid.Children.Add(bestText);

        var rateText = new TextBlock
        {
            Text = $"{item.CompletionRate30d:0}%",
            FontSize = 12.5,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        rateText.SetResourceReference(TextBlock.ForegroundProperty, "Theme.TextMuted");
        Grid.SetColumn(rateText, 4);
        grid.Children.Add(rateText);

        if (!searching)
        {
            var pinBtn = new Button
            {
                Content = isPinned ? "★ Pinned" : "☆ Pin",
                Style = (Style)FindResource(isPinned ? "BtnSecondary" : "BtnGhost"),
                Padding = new Thickness(7, 3, 7, 3),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = isPinned ? "Unpin recurring task" : "Pin recurring task (max 5)"
            };
            pinBtn.Click += (_, e) =>
            {
                e.Handled = true;
                TogglePinStreak(item.TaskId);
            };
            Grid.SetColumn(pinBtn, 5);
            grid.Children.Add(pinBtn);
        }

        row.Child = grid;
        row.MouseLeftButtonUp += (_, _) =>
        {
            _selectedStreakTaskId = item.TaskId;
            RenderRecurringStreakTable();
            if (Window.GetWindow(this) is MainWindow mw)
                mw.OpenInspector(item.TaskId, Guid.Empty);
        };
        return row;
    }

    private void TogglePinStreak(Guid taskId)
    {
        if (_pinnedStreakIds.Contains(taskId))
        {
            _pinnedStreakIds.Remove(taskId);
        }
        else
        {
            if (_pinnedStreakIds.Count >= 5)
            {
                App.Services.GetService<IToastService>()?.Info("You can pin up to 5 recurring tasks.");
                return;
            }
            _pinnedStreakIds.Add(taskId);
        }
        SavePinnedStreakIds(_pinnedStreakIds);
        RenderRecurringStreakTable();
    }

    private static List<Guid> LoadPinnedStreakIds()
    {
        try
        {
            if (File.Exists(PinnedStreaksPath))
                return JsonSerializer.Deserialize<List<Guid>>(File.ReadAllText(PinnedStreaksPath)) ?? new();
        }
        catch { }
        return new();
    }

    private static void SavePinnedStreakIds(List<Guid> ids)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PinnedStreaksPath)!);
            File.WriteAllText(PinnedStreaksPath, JsonSerializer.Serialize(ids));
        }
        catch { }
    }

    private void AddTask_Click(object sender, RoutedEventArgs e)
    {
        new AddTaskWindow { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private static SKColor ThemeSkia(string key, SKColor fallback)
    {
        try
        {
            if (System.Windows.Application.Current?.Resources[key] is SolidColorBrush b)
                return new SKColor(b.Color.R, b.Color.G, b.Color.B);
        }
        catch { }
        return fallback;
    }
}
