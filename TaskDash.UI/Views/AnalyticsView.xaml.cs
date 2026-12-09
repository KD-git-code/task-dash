using System.Windows;
using System.Windows.Controls;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using TaskDash.Application.Interfaces;

namespace TaskDash.UI.Views;

public partial class AnalyticsView : System.Windows.Controls.UserControl
{
    private readonly IAnalyticsService _analytics;
    private int _days = 7;

    // Until installer tracks real first-run date
    private static readonly DateTime AppInception = new(2026, 9, 1);

    public AnalyticsView()
    {
        InitializeComponent();
        _analytics = App.Services.GetRequiredService<IAnalyticsService>();
        Loaded += async (s, e) => await LoadAsync();
        AppEvents.DataChanged += OnDataChanged;
        Unloaded += (_, _) => AppEvents.DataChanged -= OnDataChanged;
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded) return;
        await LoadAsync();
    }

    private async void Range_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out var days))
        {
            _days = days;
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        var to = DateTime.Today;
        var from = _days >= 3650
            ? AppInception
            : to.AddDays(-_days + 1);
        if (from < AppInception) from = AppInception;

        var summary = await _analytics.GetSummaryAsync(from, to);
        RateText.Text = $"{summary.CompletionRate:0.0}%";
        ScheduledText.Text = summary.TasksScheduled.ToString();
        CompletedText.Text = summary.TasksCompleted.ToString();
        OverdueText.Text = summary.OverdueCount.ToString();
        TodayText.Text = $"{summary.CompletedToday} / {summary.ScheduledToday} completed today";
        ActiveText.Text = $"{summary.ActiveTaskDefinitions} active task definitions";

        var cats = await _analytics.GetCategoryCompletionRatesAsync(from, to);
        var catRows = cats.OrderByDescending(kv => kv.Value)
            .Select(kv => new CatRow { Display = $"{kv.Key} : {kv.Value:0.0}%" })
            .ToList();
        CategoryList.ItemsSource = catRows;
        EmptyCat.Visibility = catRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var daily = await _analytics.GetDailyStatsAsync(from, to);

        var values = daily.Select(d => d.Scheduled == 0 ? 0.0 : d.CompletionRate).ToArray();
        var labels = daily.Select(d =>
            d.Date.ToString(_days <= 7 ? "ddd" : "d MMM")).ToArray();

        CompletionChart.Series = new ISeries[]
        {
            new LineSeries<double>
            {
                Values = values,
                Name = "Completion %",
                GeometrySize = _days <= 14 ? 8 : 4,
                Stroke = new SolidColorPaint(SKColors.DodgerBlue) { StrokeThickness = 2 },
                Fill = new SolidColorPaint(SKColors.DodgerBlue.WithAlpha(40)),
                GeometryStroke = new SolidColorPaint(SKColors.DodgerBlue) { StrokeThickness = 2 },
                LineSmoothness = 0
            }
        };

        // Padding so 0% / 100% points are not clipped
        CompletionChart.DrawMargin = new Margin(50, 24, 24, 40);

        CompletionChart.XAxes = new[]
        {
            new Axis
            {
                Labels = labels,
                LabelsRotation = labels.Length > 14 ? 45 : 0,
                TextSize = 11,
                LabelsPaint = new SolidColorPaint(SKColors.DimGray),
                SeparatorsPaint = new SolidColorPaint(SKColors.LightGray) { StrokeThickness = 1 }
            }
        };

        CompletionChart.YAxes = new[]
        {
            new Axis
            {
                // Slight padding beyond 0–100 so markers stay fully visible
                MinLimit = -5,
                MaxLimit = 105,
                Labeler = v => v is < 0 or > 100 ? "" : $"{v:0}%",
                TextSize = 11,
                LabelsPaint = new SolidColorPaint(SKColors.DimGray),
                SeparatorsPaint = new SolidColorPaint(SKColors.LightGray) { StrokeThickness = 1 }
            }
        };

        var dailyRows = daily
            .OrderByDescending(d => d.Date)
            .Take(31)
            .Select(d => new DailyRow
            {
                DateLabel = d.Date.ToString("ddd d MMM"),
                Summary = d.Scheduled == 0
                    ? "—"
                    : $"{d.Completed}/{d.Scheduled}  ({d.CompletionRate:0.0}%)"
            })
            .ToList();
        DailyList.ItemsSource = dailyRows;
    }

    private class CatRow
    {
        public string Display { get; set; } = "";
    }

    private class DailyRow
    {
        public string DateLabel { get; set; } = "";
        public string Summary { get; set; } = "";
    }
}
