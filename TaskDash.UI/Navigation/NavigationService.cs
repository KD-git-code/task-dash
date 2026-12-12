using System.Windows.Controls;
using TaskDash.UI.Views;

namespace TaskDash.UI.Navigation;

/// <summary>
/// Caches main views so filters/scroll state survive navigation. Call Invalidate on theme/density/scale if needed.
/// </summary>
public sealed class NavigationService : INavigationService
{
    private readonly Dictionary<string, UserControl> _cache = new(StringComparer.OrdinalIgnoreCase);
    private string _current = "Today";

    public string CurrentTag => _current;
    public event Action<string>? Navigated;

    public UserControl GetOrCreate(string tag)
    {
        tag = Normalize(tag);
        if (_cache.TryGetValue(tag, out var existing))
            return existing;

        UserControl view = tag switch
        {
            "Tasks" => new TasksView(),
            "Planning" => new PlanningView(),
            "Calendar" => new CalendarView(),
            "Analytics" => new AnalyticsView(),
            "Settings" => new SettingsView(),
            _ => new TodayView()
        };
        _cache[tag] = view;
        return view;
    }

    public void Navigate(string tag)
    {
        _current = Normalize(tag);
        _ = GetOrCreate(_current);
        Navigated?.Invoke(_current);
    }

    public void Invalidate(string? tag = null)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            InvalidateAll();
            return;
        }
        _cache.Remove(Normalize(tag));
    }

    public void InvalidateAll() => _cache.Clear();

    private static string Normalize(string tag) =>
        string.IsNullOrWhiteSpace(tag) ? "Today" : tag.Trim();
}
