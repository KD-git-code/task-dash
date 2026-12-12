using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using TaskDash.Application.Interfaces;

namespace TaskDash.UI.Views;

public partial class AnalyticsView : UserControl
{
    private readonly IAnalyticsService _analytics;
    private bool _stale = true;

    public AnalyticsView()
    {
        InitializeComponent();
        _analytics = App.Services.GetRequiredService<IAnalyticsService>();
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

    private async Task LoadAsync()
    {
        var to = DateTime.Today;
        var from = to.AddDays(-29);

        var summary = await _analytics.GetSummaryAsync(from, to);
        var daily = await _analytics.GetDailyStatsAsync(from, to);
        var status = await _analytics.GetStatusDistributionAsync(from, to);
        var weekdays = await _analytics.GetWeekdayProductivityAsync(from, to);

        KpiCompleted.Text = summary.TasksCompleted.ToString();
        KpiRate.Text = $"{summary.CompletionRate:0}%";
        KpiDailyAvg.Text = (summary.TasksCompleted / 30.0).ToString("0.0");

        var accent = ThemeSkia("Theme.Secondary", SKColors.CornflowerBlue);
        var accentSoft = new SKColor(accent.Red, accent.Green, accent.Blue, 80);

        TrendChart.Series = new ISeries[]
        {
            new LineSeries<int>
            {
                Values = daily.Select(d => d.Completed).ToArray(),
                Name = "Completed",
                GeometrySize = 8,
                LineSmoothness = 0.6,
                Stroke = new SolidColorPaint(accent, 3),
                GeometryStroke = new SolidColorPaint(accent, 2),
                GeometryFill = new SolidColorPaint(SKColors.White),
                Fill = new SolidColorPaint(accentSoft)
            }
        };
        TrendChart.XAxes = new[]
        {
            new Axis
            {
                Labels = daily.Select(d => d.Date.Day.ToString()).ToArray(),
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

        // Horizontal stacked-style: one row stacked bars via stacked columns horizontal
        var total = Math.Max(1, status.Total);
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

        _stale = false;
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
