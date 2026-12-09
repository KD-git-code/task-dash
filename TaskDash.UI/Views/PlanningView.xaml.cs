using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;

namespace TaskDash.UI.Views;

public partial class PlanningView : System.Windows.Controls.UserControl
{
    private readonly IPlanningService _planning;
    private DateTime _weekStart;

    public PlanningView()
    {
        InitializeComponent();
        _planning = App.Services.GetRequiredService<IPlanningService>();
        _weekStart = StartOfWeek(DateTime.Today);
        Loaded += async (s, e) => await LoadWeekAsync();
    
        AppEvents.DataChanged += OnDataChanged;
        Unloaded += (_, _) => AppEvents.DataChanged -= OnDataChanged;
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded) return;
        await LoadWeekAsync();
    }


    private static DateTime StartOfWeek(DateTime day)
    {
        int diff = ((int)day.DayOfWeek + 6) % 7; // Monday start
        return day.Date.AddDays(-diff);
    }

    private async Task LoadWeekAsync()
    {
        var end = _weekStart.AddDays(6);
        WeekHeader.Text = $"{_weekStart:d MMM} – {end:d MMM yyyy}";

        var instances = await _planning.GetInstancesForWeekAsync(_weekStart, weekStartsOnMonday: true);
        var byDay = instances.GroupBy(i => i.ScheduledDate.Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var days = new List<DayPlan>();
        for (int i = 0; i < 7; i++)
        {
            var day = _weekStart.AddDays(i);
            byDay.TryGetValue(day, out var list);
            list ??= new List<TaskInstance>();

            var items = list
                .Where(x => x.Task != null)
                .OrderBy(x => x.Task!.Deadline?.TimeOfDay ?? TimeSpan.FromHours(21))
                .ThenBy(x => x.Task!.Title)
                .Select(x => new PlanItem
                {
                    Title = x.Task!.Title,
                    TimeLabel = x.Task.Deadline.HasValue
                        ? x.Task.Deadline.Value.ToString("HH:mm")
                        : "—",
                    StatusLabel = x.Status.ToString()
                })
                .ToList();

            days.Add(new DayPlan
            {
                DayLabel = day.ToString("dddd, d MMMM") + (day == DateTime.Today ? " (Today)" : ""),
                Items = items,
                EmptyLabel = items.Count == 0 ? "No tasks planned" : ""
            });
        }

        DayList.ItemsSource = days;
    }

    private async void PrevWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = _weekStart.AddDays(-7);
        await LoadWeekAsync();
    }

    private async void NextWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = _weekStart.AddDays(7);
        await LoadWeekAsync();
    }

    private async void ThisWeek_Click(object sender, RoutedEventArgs e)
    {
        _weekStart = StartOfWeek(DateTime.Today);
        await LoadWeekAsync();
    }

    private class DayPlan
    {
        public string DayLabel { get; set; } = "";
        public List<PlanItem> Items { get; set; } = new();
        public string EmptyLabel { get; set; } = "";
    }

    private class PlanItem
    {
        public string Title { get; set; } = "";
        public string TimeLabel { get; set; } = "";
        public string StatusLabel { get; set; } = "";
    }
}
