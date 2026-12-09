using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class CalendarView : UserControl
{
    private readonly IPlanningService _planning;
    private int _year;
    private int _month;

    // Soft heatmap colours (past = green/red, future = faded accent)
    private static readonly SolidColorBrush PastGreen1 = BrushFrom("#86EFAC");
    private static readonly SolidColorBrush PastGreen2 = BrushFrom("#4ADE80");
    private static readonly SolidColorBrush PastGreen3 = BrushFrom("#22C55E");
    private static readonly SolidColorBrush PastGreen4 = BrushFrom("#16A34A");
    private static readonly SolidColorBrush PastRed = BrushFrom("#FCA5A5");
    private static readonly Color SplitRed = (Color)System.Windows.Media.ColorConverter.ConvertFromString("#F87171")!;
    private static readonly Color SplitGreen = (Color)System.Windows.Media.ColorConverter.ConvertFromString("#4ADE80")!;


    public CalendarView()
    {
        InitializeComponent();
        _planning = App.Services.GetRequiredService<IPlanningService>();
        _year = DateTime.Today.Year;
        _month = DateTime.Today.Month;
        Loaded += async (_, _) => await LoadMonthAsync();
        AppEvents.DataChanged += OnDataChanged;
        Unloaded += (_, _) => AppEvents.DataChanged -= OnDataChanged;
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded) return;
        await LoadMonthAsync();
    }

    private static SolidColorBrush BrushFrom(string hex)
    {
        return (SolidColorBrush)new BrushConverter().ConvertFrom(hex)!;
    }

    private static System.Windows.Media.Brush ThemeBrush(string key, System.Windows.Media.Brush fallback)
    {
        try
        {
            if (System.Windows.Application.Current?.Resources[key] is System.Windows.Media.Brush b)
                return b;
        }
        catch { }
        return fallback;
    }

    /// <summary>
    /// Day cell background by time relative to today + completion mix.
    /// Past: all done → green intensity; partial → diagonal red/green; none done → soft red.
    /// Today: same evaluation as past (live progress).
    /// Future: faded accent if any tasks, deep gray if empty.
    /// </summary>
    private System.Windows.Media.Brush CellBackground(DateTime day, int total, int completed)
    {
        var today = DateTime.Today;
        var empty = ThemeBrush("Theme.SurfaceSunken", BrushFrom("#1F2937"));
        var deepGray = ThemeBrush("Theme.Background", BrushFrom("#111827"));

        if (day.Date > today)
        {
            // Future
            if (total <= 0)
                return deepGray;
            return FadedAccentBrush();
        }

        // Past or today
        if (total <= 0)
            return empty;

        if (completed >= total)
            return PastGreenBrush(completed);

        if (completed == 0)
            return PastRed;

        // Mixed: upper triangle soft red, lower triangle soft green
        return DiagonalSplitBrush(SplitRed, SplitGreen);
    }

    private static SolidColorBrush PastGreenBrush(int completed) => completed switch
    {
        1 => PastGreen1,
        2 => PastGreen2,
        3 => PastGreen3,
        _ => PastGreen4
    };

    private System.Windows.Media.Brush FadedAccentBrush()
    {
        try
        {
            if (System.Windows.Application.Current?.Resources["Theme.Accent"] is SolidColorBrush solid)
            {
                var c = solid.Color;
                return new SolidColorBrush(Color.FromArgb(90, c.R, c.G, c.B)); // ~35% opacity
            }
        }
        catch { }
        return new SolidColorBrush(Color.FromArgb(90, 244, 63, 94));
    }

    private static System.Windows.Media.Brush DiagonalSplitBrush(Color upper, Color lower)
    {
        // Upper-left triangle = upper colour, lower-right = lower colour (TL→BR diagonal)
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(upper), null,
            Geometry.Parse("M0,0 L1,0 L0,1 Z")));
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(lower), null,
            Geometry.Parse("M1,0 L1,1 L0,1 Z")));
        return new DrawingBrush(group)
        {
            Stretch = Stretch.Fill,
            TileMode = TileMode.None,
            Viewport = new Rect(0, 0, 1, 1),
            ViewportUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewbox = new Rect(0, 0, 1, 1),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox
        };
    }

    private static bool UseLightText(DateTime day, int total, int completed)
    {
        if (day.Date > DateTime.Today)
            return total > 0; // faded accent is mid-tone; prefer light text
        if (total <= 0) return false;
        if (completed >= total && completed >= 3) return true;
        if (completed == 0) return false; // soft red → dark text
        return false; // split / mid greens → dark text
    }


    private async Task LoadMonthAsync()
    {
        MonthHeader.Text = new DateTime(_year, _month, 1).ToString("MMMM yyyy");
        MonthGrid.Children.Clear();

        var instances = await _planning.GetInstancesForMonthAsync(_year, _month);
        var byDay = instances.GroupBy(i => i.ScheduledDate.Day)
            .ToDictionary(g => g.Key, g => g.ToList());

        var first = new DateTime(_year, _month, 1);
        int offset = ((int)first.DayOfWeek + 6) % 7; // Monday start
        int daysInMonth = DateTime.DaysInMonth(_year, _month);

        for (int i = 0; i < 42; i++)
        {
            var cell = new Border
            {
                BorderBrush = ThemeBrush("Theme.BorderSubtle", BrushFrom("#E0E0E0")),
                BorderThickness = new Thickness(0.5),
                Margin = new Thickness(1),
                Padding = new Thickness(4),
                MinHeight = 72
            };

            int dayNum = i - offset + 1;
            if (dayNum < 1 || dayNum > daysInMonth)
            {
                cell.Background = ThemeBrush("Theme.SurfaceSunken", BrushFrom("#F5F5F5"));
                MonthGrid.Children.Add(cell);
                continue;
            }

            var day = new DateTime(_year, _month, dayNum);
            byDay.TryGetValue(dayNum, out var dayInstances);
            dayInstances ??= new List<TaskInstance>();

            int completed = dayInstances.Count(x => x.Status == CompletionStatus.Completed);
            int total = dayInstances.Count;

            cell.Background = CellBackground(day, total, completed);

            if (day == DateTime.Today)
            {
                cell.BorderBrush = ThemeBrush("Theme.Accent", BrushFrom("#F43F5E"));
                cell.BorderThickness = new Thickness(2);
            }

            var lightText = UseLightText(day, total, completed);
            var textBrush = lightText
                ? Brushes.White
                : (System.Windows.Media.Brush)ThemeBrush("Theme.TextPrimary", Brushes.White);

            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = dayNum.ToString(),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4),
                Foreground = textBrush
            });

            foreach (var inst in dayInstances.Take(3))
            {
                var mark = inst.Status == CompletionStatus.Completed ? "\u2713 " :
                           inst.Status == CompletionStatus.Overdue ? "! " : "\u00b7 ";
                panel.Children.Add(new TextBlock
                {
                    Text = mark + inst.Task.Title,
                    FontSize = 10,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = textBrush,
                    ToolTip = inst.Task.Title + "\n" + inst.Status
                });
            }
            if (dayInstances.Count > 3)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "+" + (dayInstances.Count - 3) + " more",
                    FontSize = 10,
                    Foreground = lightText ? Brushes.White : Brushes.Gray
                });
            }

            cell.Child = panel;
            cell.Cursor = Cursors.Hand;
            cell.ToolTip = total == 0
                ? day.ToString("d MMMM yyyy") + "\nNo scheduled tasks\nDouble-click for details"
                : string.Format(
                    "{0:d MMMM yyyy}\nCompleted: {1}/{2}\nCompletion: {3:0.0}%\nDouble-click for details",
                    day, completed, total, completed * 100.0 / total);

            var dayCopy = day;
            var instancesCopy = dayInstances.ToList();
            cell.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2)
                {
                    var win = new DayTasksWindow(dayCopy, instancesCopy)
                    {
                        Owner = Window.GetWindow(this)
                    };
                    win.ShowDialog();
                }
            };

            MonthGrid.Children.Add(cell);
        }
    }

    private async void PrevMonth_Click(object sender, RoutedEventArgs e)
    {
        _month--;
        if (_month < 1) { _month = 12; _year--; }
        await LoadMonthAsync();
    }

    private async void NextMonth_Click(object sender, RoutedEventArgs e)
    {
        _month++;
        if (_month > 12) { _month = 1; _year++; }
        await LoadMonthAsync();
    }

    private async void GoToday_Click(object sender, RoutedEventArgs e)
    {
        var today = DateTime.Today;
        _year = today.Year;
        _month = today.Month;
        await LoadMonthAsync();
    }
}
