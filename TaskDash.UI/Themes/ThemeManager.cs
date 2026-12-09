using System.Windows;
using System.Windows.Media;
using TaskDash.Domain.Themes;

namespace TaskDash.UI.Themes;

/// <summary>
/// Central facade for colour themes.
/// Consumes ThemeCatalog (Domain) and pushes DynamicResource brushes into Application.Resources.
/// </summary>
public static class ThemeManager
{
    public const string DefaultThemeId = ThemeCatalog.DefaultId;

    private static ThemePalette? _current;
    private static string _currentId = DefaultThemeId;

    public static event Action<ThemePalette>? ThemeChanged;

    public static IReadOnlyList<ThemeDefinition> AllThemes =>
        ThemeRegistry.All.Select(t => new ThemeDefinition
        {
            Id = t.Id,
            DisplayName = t.DisplayName,
            Description = t.Description,
            BaseHex = t.BaseHex,
            SecondaryHex = t.SecondaryHex,
            AccentHex = t.AccentHex,
            IsLight = t.IsLight
        }).ToList();

    public static ThemePalette Current => _current ?? throw new InvalidOperationException("Theme not initialised. Call Initialize first.");
    public static string CurrentId => _currentId;

    public static void Initialize(string? preferredThemeId = null)
    {
        ThemeRegistry.EnsureLoaded();
        var id = string.IsNullOrWhiteSpace(preferredThemeId) || ThemeRegistry.Get(preferredThemeId) is null
            ? DefaultThemeId
            : preferredThemeId!;
        ApplyTheme(id);
    }

    /// <summary>Reload custom themes from disk and refresh the theme list consumers.</summary>
    public static void ReloadRegistry()
    {
        ThemeRegistry.ReloadFromDisk();
    }

    public static void SetTheme(string themeId)
    {
        if (ThemeRegistry.Get(themeId) is null)
            throw new ArgumentException($"Unknown theme id: {themeId}", nameof(themeId));
        ApplyTheme(themeId);
    }

    public static ThemeDefinition? GetDefinition(string themeId)
    {
        var t = ThemeRegistry.Get(themeId);
        if (t is null) return null;
        return new ThemeDefinition
        {
            Id = t.Id,
            DisplayName = t.DisplayName,
            Description = t.Description,
            BaseHex = t.BaseHex,
            SecondaryHex = t.SecondaryHex,
            AccentHex = t.AccentHex,
            IsLight = t.IsLight
        };
    }

    private static void ApplyTheme(string themeId)
    {
        var info = ThemeRegistry.Get(themeId)!;
        var def = new ThemeDefinition
        {
            Id = info.Id,
            DisplayName = info.DisplayName,
            Description = info.Description,
            BaseHex = info.BaseHex,
            SecondaryHex = info.SecondaryHex,
            AccentHex = info.AccentHex,
            IsLight = info.IsLight
        };
        var palette = BuildPalette(def);
        _current = palette;
        _currentId = themeId;

        PushToApplicationResources(palette);
        ThemeChanged?.Invoke(palette);
    }

    private static ThemePalette BuildPalette(ThemeDefinition def)
    {
        var baseC = Parse(def.BaseHex);
        var secondary = Parse(def.SecondaryHex);
        var accent = Parse(def.AccentHex);

        bool light = def.IsLight;
        bool highContrast = string.Equals(def.Id, "high-contrast", StringComparison.OrdinalIgnoreCase);

        Color background, surface, surfaceElevated, surfaceSunken, sidebarBg;
        Color border, borderSubtle, divider;
        Color textPrimary, textSecondary, textMuted, textOnSidebar, textOnSidebarMuted;
        Color navActive, navHover;

        if (light)
        {
            background = baseC;
            surface = Colors.White;
            surfaceElevated = Lerp(Colors.White, baseC, 0.04);
            surfaceSunken = Lerp(baseC, Colors.Black, 0.04);
            sidebarBg = Lerp(baseC, Colors.Black, 0.06);

            border = Lerp(baseC, Colors.Black, 0.12);
            borderSubtle = Lerp(baseC, Colors.Black, 0.07);
            divider = Lerp(baseC, Colors.Black, 0.08);

            textPrimary = Parse("#1A1A1E");
            textSecondary = Parse("#4A4A52");
            textMuted = Parse("#8A8A96");
            textOnSidebar = textPrimary;
            textOnSidebarMuted = textMuted;

            navActive = ColorWithAlpha(secondary, 0.18);
            navHover = ColorWithAlpha(secondary, 0.10);
        }
        else
        {
            background = baseC;
            surface = Lighten(baseC, 0.07);
            surfaceElevated = Lighten(baseC, 0.12);
            surfaceSunken = Darken(baseC, 0.04);
            sidebarBg = Darken(baseC, 0.08);

            border = Lighten(baseC, 0.18);
            borderSubtle = Lighten(baseC, 0.12);
            divider = Lighten(baseC, 0.14);

            textPrimary = Parse("#F4F4F5");
            textSecondary = Parse("#C4C4CC");
            textMuted = Parse("#8B8B96");
            textOnSidebar = textPrimary;
            textOnSidebarMuted = textMuted;

            navActive = ColorWithAlpha(secondary, 0.22);
            navHover = ColorWithAlpha(secondary, 0.12);
        }

        var textOnSecondary = GetContrastingText(secondary);
        var textOnAccent = GetContrastingText(accent);

        if (highContrast)
        {
            border = Parse("#FFFFFF");
            borderSubtle = Parse("#FFFFFF");
            textPrimary = Parse("#FFFFFF");
            textSecondary = Parse("#FFFFFF");
            textMuted = Parse("#FFFFFF");
            textOnSidebar = Parse("#FFFFFF");
            textOnSidebarMuted = Parse("#CCCCCC");
            surface = Parse("#000000");
            surfaceElevated = Parse("#0A0A0A");
            surfaceSunken = Parse("#000000");
            sidebarBg = Parse("#000000");
            background = Parse("#000000");
        }

        var success = light ? Parse("#16A34A") : Parse("#22C55E");
        var warning = light ? Parse("#D97706") : Parse("#F59E0B");
        var danger  = light ? Parse("#DC2626") : Parse("#F43F5E");
        var info    = secondary;

        return new ThemePalette
        {
            Definition = def,
            Base = baseC,
            Secondary = secondary,
            Accent = accent,

            Background = background,
            Surface = surface,
            SurfaceElevated = surfaceElevated,
            SurfaceSunken = surfaceSunken,
            SidebarBackground = sidebarBg,

            Border = border,
            BorderSubtle = borderSubtle,
            Divider = divider,

            TextPrimary = textPrimary,
            TextSecondary = textSecondary,
            TextMuted = textMuted,
            TextOnAccent = textOnAccent,
            TextOnSecondary = textOnSecondary,
            TextOnSidebar = textOnSidebar,
            TextOnSidebarMuted = textOnSidebarMuted,

            SecondaryHover = light ? Darken(secondary, 0.08) : Lighten(secondary, 0.10),
            AccentHover = light ? Darken(accent, 0.08) : Lighten(accent, 0.10),
            NavActiveBackground = navActive,
            NavHoverBackground = navHover,

            Success = success,
            Warning = warning,
            Danger = danger,
            Info = info,

            ProgressTrack = light ? Lerp(baseC, Colors.Black, 0.08) : Lighten(baseC, 0.15)
        };
    }

    private static void PushToApplicationResources(ThemePalette p)
    {
        var r = System.Windows.Application.Current?.Resources;
        if (r is null) return;

        void Set(string key, Color c)
        {
            var brush = new SolidColorBrush(c);
            if (brush.CanFreeze) brush.Freeze();
            r[key] = brush;
        }

        Set("Theme.Base", p.Base);
        Set("Theme.Secondary", p.Secondary);
        Set("Theme.Accent", p.Accent);

        Set("Theme.Background", p.Background);
        Set("Theme.Surface", p.Surface);
        Set("Theme.SurfaceElevated", p.SurfaceElevated);
        Set("Theme.SurfaceSunken", p.SurfaceSunken);
        Set("Theme.SidebarBackground", p.SidebarBackground);

        Set("Theme.Border", p.Border);
        Set("Theme.BorderSubtle", p.BorderSubtle);
        Set("Theme.Divider", p.Divider);

        Set("Theme.TextPrimary", p.TextPrimary);
        Set("Theme.TextSecondary", p.TextSecondary);
        Set("Theme.TextMuted", p.TextMuted);
        Set("Theme.TextOnAccent", p.TextOnAccent);
        Set("Theme.TextOnSecondary", p.TextOnSecondary);
        Set("Theme.TextOnSidebar", p.TextOnSidebar);
        Set("Theme.TextOnSidebarMuted", p.TextOnSidebarMuted);

        Set("Theme.SecondaryHover", p.SecondaryHover);
        Set("Theme.AccentHover", p.AccentHover);
        Set("Theme.NavActiveBackground", p.NavActiveBackground);
        Set("Theme.NavHoverBackground", p.NavHoverBackground);

        Set("Theme.Success", p.Success);
        Set("Theme.Warning", p.Warning);
        Set("Theme.Danger", p.Danger);
        Set("Theme.Info", p.Info);
        Set("Theme.ProgressTrack", p.ProgressTrack);

        Set("AccentBrush", p.Accent);
        Set("BackgroundBrush", p.Background);
        Set("CardBrush", p.Surface);
        Set("SecondaryBrush", p.Secondary);
    }

    #region Colour helpers

    private static Color Parse(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 6)
        {
            return Color.FromRgb(
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16));
        }
        if (hex.Length == 8)
        {
            return Color.FromArgb(
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16),
                Convert.ToByte(hex[6..8], 16));
        }
        throw new FormatException($"Invalid hex colour: #{hex}");
    }

    private static Color Lighten(Color c, double amount) => Lerp(c, Colors.White, amount);
    private static Color Darken(Color c, double amount) => Lerp(c, Colors.Black, amount);

    private static Color Lerp(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (byte)(a.A + (b.A - a.A) * t),
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));
    }

    private static Color ColorWithAlpha(Color c, double alpha)
        => Color.FromArgb((byte)(Math.Clamp(alpha, 0, 1) * 255), c.R, c.G, c.B);

    private static double RelativeLuminance(Color c)
    {
        static double Linear(double v)
        {
            v /= 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static Color GetContrastingText(Color background)
        => RelativeLuminance(background) > 0.45 ? Parse("#1A1A1E") : Colors.White;

    #endregion
}
