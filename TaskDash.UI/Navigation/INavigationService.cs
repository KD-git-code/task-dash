using System.Windows.Controls;

namespace TaskDash.UI.Navigation;

public interface INavigationService
{
    string CurrentTag { get; }
    event Action<string>? Navigated;

    void Navigate(string tag);
    UserControl GetOrCreate(string tag);
    void Invalidate(string? tag = null);
    void InvalidateAll();
}
