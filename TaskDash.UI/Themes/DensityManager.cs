using System.Windows;

namespace TaskDash.UI.Themes;

public static class DensityManager
{
    public const string Comfortable = "comfortable";
    public const string Compact = "compact";

    public static string Current { get; private set; } = Comfortable;

    public static void Apply(string? density)
    {
        var d = string.Equals(density, Compact, StringComparison.OrdinalIgnoreCase)
            ? Compact
            : Comfortable;
        Current = d;

        var r = System.Windows.Application.Current?.Resources;
        if (r is null) return;

        if (d == Compact)
        {
            Set(r, "Space.XS", 2.0);
            Set(r, "Space.SM", 4.0);
            Set(r, "Space.MD", 8.0);
            Set(r, "Space.LG", 12.0);
            Set(r, "Space.XL", 16.0);
            Set(r, "Space.XXL", 24.0);
            Set(r, "Density.RowHeight", 32.0);
            Set(r, "Density.ControlHeight", 28.0);
            Set(r, "Density.NavItemHeight", 36.0);
            Set(r, "Density.ContentPadding", 12.0);
        }
        else
        {
            Set(r, "Space.XS", 4.0);
            Set(r, "Space.SM", 8.0);
            Set(r, "Space.MD", 12.0);
            Set(r, "Space.LG", 16.0);
            Set(r, "Space.XL", 24.0);
            Set(r, "Space.XXL", 32.0);
            Set(r, "Density.RowHeight", 40.0);
            Set(r, "Density.ControlHeight", 34.0);
            Set(r, "Density.NavItemHeight", 42.0);
            Set(r, "Density.ContentPadding", 20.0);
        }
    }

    private static void Set(ResourceDictionary r, string key, double value)
        => r[key] = value;
}
