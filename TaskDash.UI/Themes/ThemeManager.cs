using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Domain.Themes;
using TaskDash.UI.Motion;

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
        ThemeRegistry.All.Select(ToDefinition).ToList();

    public static ThemePalette Current => _current ?? throw new InvalidOperationException("Theme not initialised. Call Initialize first.");
    public static string CurrentId => _currentId;

    public static void Initialize(string? preferredThemeId = null)
    {
        ThemeRegistry.EnsureLoaded();
        var id = string.IsNullOrWhiteSpace(preferredThemeId) || ThemeRegistry.Get(preferredThemeId) is null
            ? DefaultThemeId
            : preferredThemeId!;
        ApplyTheme(id, animate: false);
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
        ApplyTheme(themeId, animate: true);
    }

    public static ThemeDefinition? GetDefinition(string themeId)
    {
        var t = ThemeRegistry.Get(themeId);
        return t is null ? null : ToDefinition(t);
    }

    private static ThemeDefinition ToDefinition(ThemeInfo t) => new()
    {
        Id = t.Id,
        DisplayName = t.DisplayName,
        Description = t.Description,
        BaseHex = t.BaseHex,
        SecondaryHex = t.SecondaryHex,
        AccentHex = t.AccentHex,
        IsLight = t.IsLight,
        OnSecondaryTextHex = t.OnSecondaryTextHex,
        OnAccentTextHex = t.OnAccentTextHex
    };

    private static void ApplyTheme(string themeId, bool animate = false)
    {
        var info = ThemeRegistry.Get(themeId)!;
        var def = ToDefinition(info);
        var palette = BuildPalette(def);
        _current = palette;
        _currentId = themeId;

        var shouldAnimate = animate;
        if (shouldAnimate)
        {
            try
            {
                var motion = App.Services?.GetService<IMotionService>();
                if (motion != null) shouldAnimate = motion.EffectiveEnabled;
            }
            catch { }
        }

        PushToApplicationResources(palette, shouldAnimate);

        // Isolate subscribers — one handler must not abort the theme switch
        var handlers = ThemeChanged;
        if (handlers == null) return;
        foreach (Action<ThemePalette> handler in handlers.GetInvocationList())
        {
            try { handler(palette); }
            catch { /* ignore */ }
        }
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

            textPrimary = Parse("#16181D");
            textSecondary = Parse("#464B55");
            textMuted = Parse("#646975");
            textOnSidebar = textPrimary;
            textOnSidebarMuted = textMuted;

            navActive = ColorWithAlpha(secondary, 0.22);
            navHover = ColorWithAlpha(secondary, 0.11);
        }
        else
        {
            background = baseC;
            surface = Lighten(baseC, 0.065);
            surfaceElevated = Lighten(baseC, 0.115);
            surfaceSunken = Darken(baseC, 0.045);
            sidebarBg = Darken(baseC, 0.075);

            border = Lighten(baseC, 0.19);
            borderSubtle = Lighten(baseC, 0.11);
            divider = Lighten(baseC, 0.13);

            textPrimary = Parse("#F4F4F6");
            textSecondary = Lerp(Parse("#C8CAD2"), Lighten(baseC, 0.72), 0.20);
            textMuted = Lerp(Parse("#9B9EA8"), Lighten(baseC, 0.60), 0.20);
            textOnSidebar = textPrimary;
            textOnSidebarMuted = textMuted;

            navActive = ColorWithAlpha(secondary, 0.20);
            navHover = ColorWithAlpha(secondary, 0.10);
        }

        // Prefer catalog-authored on-fill labels; fall back to WCAG contrast pick.
        var textOnSecondary = TryParseOptional(def.OnSecondaryTextHex) ?? GetContrastingText(secondary);
        var textOnAccent = TryParseOptional(def.OnAccentTextHex) ?? GetContrastingText(accent);

        if (highContrast)
        {
            border = Parse("#FFFFFF");
            borderSubtle = Parse("#FFFFFF");
            divider = Parse("#FFFFFF");
            textPrimary = Parse("#FFFFFF");
            textSecondary = Parse("#FFFFFF");
            textMuted = Parse("#E5E5E5");
            textOnSidebar = Parse("#FFFFFF");
            textOnSidebarMuted = Parse("#E5E5E5");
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

        var secondaryHover = highContrast
            ? Parse("#D4D4D8")
            : (light ? Darken(secondary, 0.10) : Lighten(secondary, 0.10));
        var accentHover = highContrast
            ? Parse("#E6E600")
            : (light ? Darken(accent, 0.10) : Lighten(accent, 0.10));

        // NavActiveForeground: readable on sidebarBg even when Secondary is pastel (e.g. Soft Dawn)
        var navActiveForeground = ContrastRatio(secondary, sidebarBg) >= 4.2
            ? secondary
            : (light ? Darken(secondary, 0.45) : textPrimary);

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

            SecondaryHover = secondaryHover,
            AccentHover = accentHover,
            NavActiveBackground = navActive,
            NavHoverBackground = navHover,
            NavActiveForeground = navActiveForeground,

            Success = success,
            Warning = warning,
            Danger = danger,
            Info = info,

            ProgressTrack = light ? Lerp(baseC, Colors.Black, 0.08) : Lighten(baseC, 0.15)
        };
    }

    /// <summary>
    /// Live theme brushes. Same idea as MaterialDesignInXaml / Fluent:
    /// keep unfrozen <see cref="SolidColorBrush"/> instances and mutate <c>Color</c> in place.
    /// WPF may freeze a brush after it is published as a resource — always clone when frozen
    /// before writing <c>Color</c> (that was the theme-switch crash).
    /// </summary>
    private static readonly Dictionary<string, SolidColorBrush> LiveBrushes =
        new(StringComparer.Ordinal);

    private static void PushToApplicationResources(ThemePalette p, bool animate = false)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;
        var r = app.Resources;
        if (r is null) return;

        // Theme switches must run on the UI thread (Freezable + ResourceDictionary rules).
        var dispatcher = app.Dispatcher;
        if (!dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => PushToApplicationResources(p, animate));
            return;
        }

        void SetBrushColor(SolidColorBrush brush, Color target)
        {
            if (animate && brush.Color != target)
            {
                var anim = new ColorAnimation
                {
                    To = target,
                    Duration = TimeSpan.FromMilliseconds(220),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                anim.Completed += (_, _) =>
                {
                    try
                    {
                        brush.Color = target;
                        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                    }
                    catch { }
                };
                brush.BeginAnimation(SolidColorBrush.ColorProperty, anim);
            }
            else
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = target;
            }
        }

        void Set(string key, Color c)
        {
            try
            {
                if (LiveBrushes.TryGetValue(key, out var live))
                {
                    live = EnsureMutable(live);
                    LiveBrushes[key] = live;
                    if (!ReferenceEquals(r[key] as SolidColorBrush, live))
                        r[key] = live;
                    SetBrushColor(live, c);
                    return;
                }

                // Adopt existing app resource if present (App.xaml placeholders are often frozen).
                if (r.Contains(key) && r[key] is SolidColorBrush existing)
                {
                    existing = EnsureMutable(existing);
                    LiveBrushes[key] = existing;
                    r[key] = existing;
                    SetBrushColor(existing, c);
                    return;
                }

                var brush = new SolidColorBrush(c);
                LiveBrushes[key] = brush;
                r[key] = brush;
            }
            catch
            {
                // Last resort: brand-new mutable brush so one bad key cannot crash the switch
                try
                {
                    var brush = new SolidColorBrush(c);
                    LiveBrushes[key] = brush;
                    r[key] = brush;
                }
                catch
                {
                    // Swallow — remaining keys still apply
                }
            }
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
        Set("Theme.TextOnAccentHover", GetContrastingText(p.AccentHover));
        Set("Theme.TextOnSecondaryHover", GetContrastingText(p.SecondaryHover));
        Set("Theme.TextOnDanger", GetContrastingText(p.Danger));
        Set("Theme.TextOnSuccess", GetContrastingText(p.Success));
        Set("Theme.TextOnWarning", GetContrastingText(p.Warning));

        Set("Theme.SecondaryHover", p.SecondaryHover);
        Set("Theme.AccentHover", p.AccentHover);
        Set("Theme.NavActiveBackground", p.NavActiveBackground);
        Set("Theme.NavHoverBackground", p.NavHoverBackground);
        Set("Theme.NavActiveForeground", p.NavActiveForeground);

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

    /// <summary>Return an unfrozen brush, cloning when WPF has frozen the instance.</summary>
    private static SolidColorBrush EnsureMutable(SolidColorBrush brush)
    {
        if (!brush.IsFrozen)
            return brush;
        // Clone() yields a modifiable copy; CloneCurrentValue keeps the current Color.
        return brush.CloneCurrentValue();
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

    private static Color? TryParseOptional(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        try { return Parse(hex); }
        catch { return null; }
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

    /// <summary>
    /// WCAG-style contrast for custom / unauthored themes: choose near-black or white.
    /// Bias toward dark when luminance is mid-to-high so mint/cyan/gold never keep white labels.
    /// </summary>
    private static Color GetContrastingText(Color background)
    {
        var dark = Parse("#1A1A1E");
        var light = Colors.White;
        var lum = RelativeLuminance(background);
        // Hard bias: anything in the upper half of the luminance scale uses dark text.
        if (lum >= 0.40) return dark;
        return ContrastRatio(dark, background) >= ContrastRatio(light, background)
            ? dark
            : light;
    }

    private static double ContrastRatio(Color a, Color b)
    {
        var l1 = RelativeLuminance(a);
        var l2 = RelativeLuminance(b);
        var lighter = Math.Max(l1, l2);
        var darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    #endregion
}
