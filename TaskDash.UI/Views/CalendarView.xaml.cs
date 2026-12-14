using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Controls;
using TaskDash.UI.Models;
using TaskDash.UI.Motion;
using TaskDash.UI.Services;
using TaskDash.UI.Themes;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class CalendarView : UserControl
{
    private readonly IPlanningService _planning;
    private readonly IMotionService? _motion;
    private int _year;
    private int _month;
    private DateTime? _selectedDay;
    private List<Domain.Entities.TaskInstance> _selectedInstances = new();
    private readonly Application.Interfaces.ITaskService? _tasks;
    private readonly Dictionary<DateTime, Border> _dayCells = new();
    private bool _stale = true;

    // Soft heatmap colours (past = green/red, future = faded accent)

    public CalendarView()
    {
        InitializeComponent();
        _planning = App.Services.GetRequiredService<IPlanningService>();
        _motion = App.Services.GetService<IMotionService>();
        try { _tasks = App.Services.GetRequiredService<Application.Interfaces.ITaskService>(); } catch { }
        _year = DateTime.Today.Year;
        _month = DateTime.Today.Month;
        AppEvents.DataChanged += OnDataChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_stale)
            await LoadMonthAsync();
    }

    private async void OnThemeChanged(ThemePalette _)
    {
        if (!IsLoaded)
        {
            _stale = true;
            return;
        }
        await LoadMonthAsync();
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded)
        {
            _stale = true;
            return;
        }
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
            if (total <= 0)
                return deepGray;
            return FadedThemeBrush("Theme.Accent", 90);
        }

        if (total <= 0)
            return empty;

        if (completed >= total)
            return ThemeSuccessIntensity(completed);

        if (completed == 0)
            return FadedThemeBrush("Theme.Danger", 160);

        var red = ThemeColor("Theme.Danger", Color.FromRgb(0xF8, 0x71, 0x71));
        var green = ThemeColor("Theme.Success", Color.FromRgb(0x4A, 0xDE, 0x80));
        return DiagonalSplitBrush(red, green);
    }

    private System.Windows.Media.Brush ThemeSuccessIntensity(int completed)
    {
        var c = ThemeColor("Theme.Success", Color.FromRgb(0x22, 0xC5, 0x5E));
        byte a = completed switch
        {
            1 => 120,
            2 => 160,
            3 => 200,
            _ => 230
        };
        var brush = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }

    private System.Windows.Media.Brush FadedThemeBrush(string key, byte alpha)
    {
        var c = ThemeColor(key, Color.FromRgb(0xF4, 0x3F, 0x5E));
        var brush = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }

    private static Color ThemeColor(string key, Color fallback)
    {
        try
        {
            if (System.Windows.Application.Current?.Resources[key] is SolidColorBrush solid)
                return solid.Color;
        }
        catch { }
        return fallback;
    }

    private static System.Windows.Media.Brush DiagonalSplitBrush(Color upper, Color lower)
    {
        // Upper-left triangle = upper colour, lower-right = lower colour (TL→BR diagonal)
        var upperBrush = new SolidColorBrush(upper); upperBrush.Freeze();
        var lowerBrush = new SolidColorBrush(lower); lowerBrush.Freeze();
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(
            upperBrush, null,
            Geometry.Parse("M0,0 L1,0 L0,1 Z")));
        group.Children.Add(new GeometryDrawing(
            lowerBrush, null,
            Geometry.Parse("M1,0 L1,1 L0,1 Z")));
        group.Freeze();
        var db = new DrawingBrush(group)
        {
            Stretch = Stretch.Fill,
            TileMode = TileMode.None,
            Viewport = new Rect(0, 0, 1, 1),
            ViewportUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewbox = new Rect(0, 0, 1, 1),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox
        };
        db.Freeze();
        return db;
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
        _dayCells.Clear();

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

            int completed = dayInstances.Count(x => x.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate);
            int total = dayInstances.Count;

            cell.Background = CellBackground(day, total, completed);
            cell.CornerRadius = new CornerRadius(6);
            cell.Margin = new Thickness(2);
            cell.Padding = new Thickness(6, 4, 6, 4);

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
                var mark = inst.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate ? "\u2713 " :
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
                    Foreground = lightText ? Brushes.White : ThemeBrush("Theme.TextMuted", Brushes.Gray)
                });
            }

            cell.Child = panel;
            cell.Cursor = Cursors.Hand;
            cell.Focusable = true;
            AutomationProperties.SetName(cell, total == 0
                ? $"{day:d MMMM yyyy}, no scheduled tasks"
                : $"{day:d MMMM yyyy}, {completed} of {total} completed");
            cell.ToolTip = total == 0
                ? day.ToString("d MMMM yyyy") + "\nNo scheduled tasks\nClick for details"
                : string.Format(
                    "{0:d MMMM yyyy}\nCompleted: {1}/{2}\nCompletion: {3:0.0}%\nClick for details",
                    day, completed, total, completed * 100.0 / total);

            var dayCopy = day;
            var instancesCopy = dayInstances.ToList();
            cell.MouseLeftButtonDown += (_, e) =>
            {
                SelectDay(dayCopy, instancesCopy);
                e.Handled = true;
            };
            cell.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Enter or Key.Space)
                {
                    SelectDay(dayCopy, instancesCopy);
                    e.Handled = true;
                }
            };

            _dayCells[day] = cell;
            ApplyCellBorder(cell, day);

            MonthGrid.Children.Add(cell);
        }

        // Prefer keep selection or default to today
        if (_selectedDay is DateTime sd && sd.Month == _month && sd.Year == _year
            && byDay.ContainsKey(sd.Day))
            SelectDay(sd, byDay[sd.Day]);
        else if (DateTime.Today.Month == _month && DateTime.Today.Year == _year)
        {
            byDay.TryGetValue(DateTime.Today.Day, out var todayList);
            SelectDay(DateTime.Today, todayList ?? new List<Domain.Entities.TaskInstance>());
        }

        _stale = false;
    }


    private void ApplyCellBorder(Border cell, DateTime day)
    {
        if (_selectedDay == day)
        {
            cell.BorderBrush = ThemeBrush("Theme.Secondary", BrushFrom("#6366F1"));
            cell.BorderThickness = new Thickness(2);
        }
        else if (day == DateTime.Today)
        {
            cell.BorderBrush = ThemeBrush("Theme.Accent", BrushFrom("#F43F5E"));
            cell.BorderThickness = new Thickness(2);
        }
        else
        {
            cell.BorderBrush = ThemeBrush("Theme.BorderSubtle", BrushFrom("#E0E0E0"));
            cell.BorderThickness = new Thickness(0.5);
        }
    }

    private void SelectDay(DateTime day, List<Domain.Entities.TaskInstance> instances)
    {
        var previous = _selectedDay;
        _selectedDay = day;
        _selectedInstances = instances;

        if (previous is DateTime prev && _dayCells.TryGetValue(prev, out var prevCell))
            ApplyCellBorder(prevCell, prev);
        if (_dayCells.TryGetValue(day, out var nextCell))
            ApplyCellBorder(nextCell, day);

        if (DetailTitle != null)
            DetailTitle.Text = day.ToString("dddd, d MMMM yyyy");
        if (DetailSub != null)
        {
            var done = instances.Count(i => i.Status is Domain.Entities.CompletionStatus.Completed
                or Domain.Entities.CompletionStatus.CompletedLate);
            DetailSub.Text = instances.Count == 0
                ? "No tasks"
                : $"{done}/{instances.Count} complete";
        }
        DetailList.Children.Clear();
        if (instances.Count == 0)
        {
            DetailList.Children.Add(new TextBlock
            {
                Text = "Nothing scheduled.",
                Foreground = ThemeBrush("Theme.TextMuted", Brushes.Gray),
                Margin = new Thickness(0, 8, 0, 0)
            });
            return;
        }
        foreach (var inst in instances)
        {
            var row = new TaskRowControl
            {
                Vm = TaskRowVm.FromInstance(inst, showDeadlineTime: true),
                MenuMode = TaskRowMenuMode.Stream
            };
            if (_tasks != null)
                TaskRowActions.Wire(row, this, _tasks);
            DetailList.Children.Add(row);
        }
    }

    private void DetailAdd_Click(object sender, RoutedEventArgs e)
    {
        var day = _selectedDay ?? DateTime.Today;
        new AddTaskWindow(presetDate: day) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private async void PrevMonth_Click(object sender, RoutedEventArgs e)
    {
        _month--;
        if (_month < 1) { _month = 12; _year--; }
        await LoadMonthAnimatedAsync(direction: -1);
    }

    private async void NextMonth_Click(object sender, RoutedEventArgs e)
    {
        _month++;
        if (_month > 12) { _month = 1; _year++; }
        await LoadMonthAnimatedAsync(direction: 1);
    }

    private async void GoToday_Click(object sender, RoutedEventArgs e)
    {
        var today = DateTime.Today;
        var dir = (today.Year * 12 + today.Month).CompareTo(_year * 12 + _month);
        _year = today.Year;
        _month = today.Month;
        await LoadMonthAnimatedAsync(direction: dir);
    }

    private async Task LoadMonthAnimatedAsync(int direction)
    {
        await LoadMonthAsync();
        if (_motion is not { EffectiveEnabled: true }) return;

        var offset = direction == 0 ? 0.0 : direction * 20.0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(160);

        MonthHeader.Opacity = 0.25;
        MonthGrid.Opacity = 0.35;
        MonthHeader.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 1.0, dur) { EasingFunction = ease });
        MonthGrid.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1.0, dur) { EasingFunction = ease });

        if (Math.Abs(offset) > 0.1)
        {
            MonthHeaderTransform.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(offset, 0, dur) { EasingFunction = ease });
            MonthGridTransform.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(offset * 1.1, 0, dur) { EasingFunction = ease });
        }
    }
}
