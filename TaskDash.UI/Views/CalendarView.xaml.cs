using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Windows;
using TaskDash.UI.Controls;
using TaskDash.UI.Models;

namespace TaskDash.UI.Views;

public partial class CalendarView : UserControl
{
    private readonly IPlanningService _planning;
    private int _year;
    private int _month;
    private DateTime? _selectedDay;
    private List<Domain.Entities.TaskInstance> _selectedInstances = new();
    private readonly Application.Interfaces.ITaskService? _tasks;
    private bool _stale = true;

    // Soft heatmap colours (past = green/red, future = faded accent)

    public CalendarView()
    {
        InitializeComponent();
        _planning = App.Services.GetRequiredService<IPlanningService>();
        try { _tasks = App.Services.GetRequiredService<Application.Interfaces.ITaskService>(); } catch { }
        _year = DateTime.Today.Year;
        _month = DateTime.Today.Month;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppEvents.DataChanged -= OnDataChanged;
        AppEvents.DataChanged += OnDataChanged;
        if (_stale)
            await LoadMonthAsync();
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
        return new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
    }

    private System.Windows.Media.Brush FadedThemeBrush(string key, byte alpha)
    {
        var c = ThemeColor(key, Color.FromRgb(0xF4, 0x3F, 0x5E));
        return new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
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
                SelectDay(dayCopy, instancesCopy);
                e.Handled = true;
            };

            if (_selectedDay == day)
            {
                cell.BorderBrush = ThemeBrush("Theme.Secondary", BrushFrom("#6366F1"));
                cell.BorderThickness = new Thickness(2);
            }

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


    private void SelectDay(DateTime day, List<Domain.Entities.TaskInstance> instances)
    {
        _selectedDay = day;
        _selectedInstances = instances;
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
            var row = new TaskRowControl { Vm = TaskRowVm.FromInstance(inst), MenuMode = TaskRowMenuMode.Stream };
            if (_tasks != null)
            {
                row.CompleteRequested += async vm => { await _tasks.CompleteInstanceAsync(vm.InstanceId); AppEvents.RaiseDataChanged(); };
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
                    if (MessageBox.Show("Archive?", "Archive", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                    await _tasks.ArchiveTaskAsync(vm.TaskId);
                    AppEvents.RaiseDataChanged();
                };
                row.DeleteRequested += async vm =>
                {
                    if (MessageBox.Show("Delete permanently?", "Delete", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                    await _tasks.DeleteTaskAsync(vm.TaskId);
                    AppEvents.RaiseDataChanged();
                };
            }
            DetailList.Children.Add(row);
        }
    }

    private void DetailAdd_Click(object sender, RoutedEventArgs e)
    {
        var day = _selectedDay ?? DateTime.Today;
        var win = new AddTaskWindow(presetDate: day) { Owner = Window.GetWindow(this) };
        if (win.ShowDialog() == true) AppEvents.RaiseDataChanged();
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
