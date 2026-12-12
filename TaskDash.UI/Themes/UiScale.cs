using System.Windows;

namespace TaskDash.UI.Themes;

/// <summary>
/// Scales font/spacing tokens (100 / 125 / 150). System DPI remains WPF default.
/// </summary>
public static class UiScale
{
    public static void Apply(int percent)
    {
        if (percent is not (100 or 125 or 150))
            percent = 100;
        var factor = percent / 100.0;
        var app = System.Windows.Application.Current;
        if (app == null) return;

        void Set(string key, double baseVal)
        {
            app.Resources[key] = baseVal * factor;
        }

        // Best-effort: only set keys that exist or are useful as free resources
        Set("Scale.Factor", factor);
        app.Resources["Scale.Percent"] = percent;

        try
        {
            if (app.Resources["Font.Size.Body"] is double body)
                app.Resources["Font.Size.Body"] = 13 * factor;
            else
                app.Resources["Font.Size.Body"] = 13 * factor;
        }
        catch { }

        app.Resources["Font.Size.Body"] = 13 * factor;
        app.Resources["Font.Size.Title"] = 20 * factor;
        app.Resources["Font.Size.Meta"] = 11 * factor;
    }
}
