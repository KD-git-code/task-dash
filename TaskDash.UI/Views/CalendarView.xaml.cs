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

    // GitHub-style greens (activity intensity by completed count)
    private static readonly SolidColorBrush Level0 = BrushFrom("#EBEDF0"); // none
    private static readonly SolidColorBrush Level1 = BrushFrom("#9BE9A8"); // low
    private static readonly SolidColorBrush Level2 = BrushFrom("#40C463"); // moderate
    private static readonly SolidColorBrush Level3 = BrushFrom("#30A14E"); // high
    private static readonly SolidColorBrush Level4 = BrushFrom("#216E39"); // very high
    // Incomplete / poor day (had tasks but low completion)
    private static readonly SolidColorBrush LevelMiss = BrushFrom("#F0C0A0");
    // Outside-month / today border pulled from theme at render time (see ThemeBrush)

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
    /// GitHub-style intensity based on how many tasks were completed that day.
    /// Days with scheduled tasks but near-zero completion get a muted warning tint.
    /// </summary>
    private static SolidColorBrush HeatBrush(int total, int completed)
    {
        if (total <= 0)
            return Level0;

        var rate = completed * 100.0 / total;

        // Scheduled work but almost nothing finished → warning tint
        if (completed == 0 || rate < 25)
            return LevelMiss;

        // Intensity by completed count (like GitHub contribution squares)
        return completed switch
        {
            1 => Level1,
            2 => Level2,
            3 => Level3,
            _ => Level4 // 4+
        };
    }

    private static bool UseLightText(int total, int completed)
    {
        if (total <= 0) return false;
        if (completed == 0) return false;
        // Dark greens need white text
        return completed >= 3;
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

            cell.Background = HeatBrush(total, completed);

            if (day == DateTime.Today)
            {
                cell.BorderBrush = ThemeBrush("Theme.Accent", BrushFrom("#F43F5E"));
                cell.BorderThickness = new Thickness(2);
            }

            var lightText = UseLightText(total, completed);
            var textBrush = lightText ? Brushes.White : Brushes.Black;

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
