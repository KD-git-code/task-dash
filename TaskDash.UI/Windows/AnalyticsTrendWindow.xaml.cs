using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Motion;
using TaskDash.UI.Themes;

namespace TaskDash.UI.Windows;

public partial class AnalyticsTrendWindow : Window
{
    private readonly IAnalyticsService _analytics;
    private readonly IMotionService? _motion;
    private int _days;
    private int _offsetDays;

    public AnalyticsTrendWindow(IAnalyticsService analytics, int initialDays = 90, int initialOffsetDays = 0)
    {
        InitializeComponent();
        _analytics = analytics ?? throw new ArgumentNullException(nameof(analytics));
        _motion = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<IMotionService>(App.Services);
        _days = initialDays;
        _offsetDays = initialOffsetDays;

        // Size to the visible work area (no Win32 GDI white-flash from maximized HWND)
        var area = SystemParameters.WorkArea;
        Left = area.Left;
        Top = area.Top;
        Width = area.Width;
        Height = area.Height;

        Loaded += async (_, _) => await LoadDataAsync(slideDirection: 0);
        ContentRendered += (_, _) =>
        {
            if (_motion is { EffectiveEnabled: true })
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            }
            else
            {
                Opacity = 1;
            }
        };
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private async Task LoadDataAsync(int slideDirection)
    {
        var to = DateTime.Today.AddDays(-_offsetDays);
        var from = to.AddDays(-(_days - 1));

        var daily = await _analytics.GetDailyStatsAsync(from, to);

        // Top bar title & subtitle & summary stats
        RangeSubtitleText.Text = $"{from:d MMM yyyy} – {to:d MMM yyyy}";
        
        var totalCompleted = daily.Sum(d => d.Completed);
        var daysCount = Math.Max(1, daily.Count);
        var dailyAvg = (double)totalCompleted / daysCount;
        
        string peakStr = "None";
        if (daily.Count > 0)
        {
            var peak = daily.MaxBy(d => d.Completed);
            if (peak is { Completed: > 0 })
                peakStr = $"{peak.Completed} on {peak.Date:d MMM}";
        }
        SummaryStatsText.Text = $"{totalCompleted} completed · {dailyAvg:0.1}/day · Peak: {peakStr}";

        NextBtn.IsEnabled = _offsetDays > 0;
        UpdateRangePillStyles();

        var accent = ThemeSkia("Theme.Secondary", SKColors.CornflowerBlue);
        var accentSoft = new SKColor(accent.Red, accent.Green, accent.Blue, 80);
        var surfaceColor = ThemeSkia("Theme.Surface", SKColors.White);

        FullTrendChart.Series = new ISeries[]
        {
            new LineSeries<int>
            {
                Values = daily.Select(d => d.Completed).ToArray(),
                Name = "Completed",
                GeometrySize = _days > 90 ? 0 : 7,
                LineSmoothness = 0.55,
                Stroke = new SolidColorPaint(accent, 3),
                GeometryStroke = new SolidColorPaint(accent, 2),
                GeometryFill = new SolidColorPaint(surfaceColor),
                Fill = new SolidColorPaint(accentSoft)
            }
        };

        FullTrendChart.XAxes = new[]
        {
            new Axis
            {
                Labels = daily.Select(d => _days <= 90 ? d.Date.ToString("d MMM") : d.Date.ToString("MMM yy")).ToArray(),
                LabelsPaint = new SolidColorPaint(ThemeSkia("Theme.TextMuted", SKColors.Gray)),
                TextSize = 11,
                SeparatorsPaint = null
            }
        };

        FullTrendChart.YAxes = new[]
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
            var offset = slideDirection * 24.0;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(180);
            FullTrendChartTransform.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(offset, 0, dur) { EasingFunction = ease });
            FullTrendChart.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0.35, 1.0, dur) { EasingFunction = ease });
        }
    }

    private void UpdateRangePillStyles()
    {
        var active = FindResource("BtnSecondary") as Style;
        var ghost = FindResource("BtnGhost") as Style;
        Btn30d.Style = _days == 30 ? active : ghost;
        Btn60d.Style = _days == 60 ? active : ghost;
        Btn90d.Style = _days == 90 ? active : ghost;
        Btn180d.Style = _days == 180 ? active : ghost;
        Btn365d.Style = _days == 365 ? active : ghost;
    }

    private async void Prev_Click(object sender, RoutedEventArgs e)
    {
        _offsetDays += _days;
        await LoadDataAsync(slideDirection: -1);
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        _offsetDays = Math.Max(0, _offsetDays - _days);
        await LoadDataAsync(slideDirection: 1);
    }

    private async void Range_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && int.TryParse(b.Tag as string, out var days) && days != _days)
        {
            _days = days;
            await LoadDataAsync(slideDirection: 0);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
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
