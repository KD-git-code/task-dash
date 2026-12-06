namespace TaskDash.UI;

/// <summary>
/// Lightweight pub/sub so any view can refresh after task data changes
/// (create / edit / delete / complete) without tight coupling.
/// </summary>
public static class AppEvents
{
    public static event Action? DataChanged;

    public static void RaiseDataChanged()
    {
        try
        {
            DataChanged?.Invoke();
        }
        catch
        {
            // Individual view handlers must not break others
        }
    }
}
