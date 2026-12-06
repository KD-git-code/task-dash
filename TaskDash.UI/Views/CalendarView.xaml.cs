using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class CalendarView : System.Windows.Controls.UserControl
{
    private readonly IPlanningService _planning;
    private int _year;
    private int _month;

    public CalendarView()
    {
        InitializeComponent();
        _planning = App.Services.GetRequiredService<IPlanningService>();
        _year = DateTime.Today.Year;
        _month = DateTime.Today.Month;
        Loaded += async (s, e) => await LoadMonthAsync();
    }

    private async Task LoadMonthAsync()
    {
        MonthHeader.Text = new DateTime(_year, _month, 1).ToString("MMMM yyyy");
        MonthGrid.Children.Clear();

        var instances = await _planning.GetInstancesForMonthAsync(_year, _month);
        var byDay = instances.GroupBy(i => i.ScheduledDate.Day)
            .ToDictionary(g => g.Key, g => g.ToList());

        var first = new DateTime(_year, _month, 1);
        int offset = ((int)first.DayOfWeek + 6) % 7;
        int daysInMonth = DateTime.DaysInMonth(_year, _month);

        for (int i = 0; i < 42; i++)
        {
            var cell = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)),
                BorderThickness = new Thickness(0.5),
                Margin = new Thickness(1),
                Padding = new Thickness(4),
                Background = Brushes.White,
                MinHeight = 72
            };

            int dayNum = i - offset + 1;
            if (dayNum < 1 || dayNum > daysInMonth)
            {
                cell.Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0));
                MonthGrid.Children.Add(cell);
                continue;
            }

            var day = new DateTime(_year, _month, dayNum);
            byDay.TryGetValue(dayNum, out var dayInstances);
            dayInstances ??= new List<TaskInstance>();

            int completed = dayInstances.Count(x => x.Status == CompletionStatus.Completed);
            int total = dayInstances.Count;
            double rate = total == 0 ? -1 : completed * 100.0 / total;

            if (day == DateTime.Today)
            {
                cell.BorderBrush = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD4));
                cell.BorderThickness = new Thickness(2);
            }

            if (rate >= 0)
            {
                byte alpha = (byte)Math.Clamp(30 + (int)(rate * 1.2), 30, 180);
                cell.Background = new SolidColorBrush(Color.FromArgb(alpha, 0x00, 0x78, 0xD4));
            }

            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = dayNum.ToString(),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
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
                    ToolTip = inst.Task.Title + "\n" + inst.Status
                });
            }
            if (dayInstances.Count > 3)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "+" + (dayInstances.Count - 3) + " more",
                    FontSize = 10,
                    Foreground = Brushes.Gray
                });
            }

            cell.Child = panel;
            cell.Cursor = Cursors.Hand;
            cell.ToolTip = total == 0
                ? day.ToString("d MMMM yyyy") + "\nDouble-click for details"
                : string.Format("{0:d MMMM yyyy}\nCompleted: {1}/{2}\nCompletion: {3:0.0}%\nDouble-click for details",
                    day, completed, total, total > 0 ? completed * 100.0 / total : 0);

            var dayCopy = day;
            var instancesCopy = dayInstances.ToList();
            cell.MouseLeftButtonDown += (s, e) =>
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
