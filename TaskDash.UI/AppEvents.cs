using System.Windows;
using System.Windows.Threading;

namespace TaskDash.UI;

/// <summary>
/// Lightweight pub/sub so any view can refresh after task data changes
/// (create / edit / delete / complete) without tight coupling.
/// Handlers are invoked on the UI dispatcher, isolated from each other.
/// </summary>
public static class AppEvents
{
    public static event Action? DataChanged;

    public static void RaiseDataChanged()
    {
        var handlers = DataChanged;
        if (handlers == null) return;

        void InvokeAll()
        {
            foreach (Action handler in handlers.GetInvocationList())
            {
                try
                {
                    handler();
                }
                catch
                {
                    // One view must not break the others
                }
            }
        }

        // Fully qualify: bare "Application" binds to the TaskDash.Application namespace.
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            InvokeAll();
            return;
        }

        if (dispatcher.CheckAccess())
            InvokeAll();
        else
            dispatcher.BeginInvoke(InvokeAll, DispatcherPriority.DataBind);
    }
}
