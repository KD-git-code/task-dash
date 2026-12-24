namespace TaskDash.Domain.Themes;

public sealed class ThemeInfo
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required string BaseHex { get; init; }
    public required string SecondaryHex { get; init; }
    public required string AccentHex { get; init; }
    public bool IsLight { get; init; }
    /// <summary>False for user-defined themes stored in custom-themes.json.</summary>
    public bool IsBuiltIn { get; init; } = true;

    /// <summary>
    /// Optional explicit label colour for text on Secondary fills (buttons, chips).
    /// When null, ThemeManager derives it from luminance / contrast.
    /// </summary>
    public string? OnSecondaryTextHex { get; init; }

    /// <summary>
    /// Optional explicit label colour for text on Accent fills.
    /// </summary>
    public string? OnAccentTextHex { get; init; }

    public override string ToString() => DisplayName;
}

/// <summary>
/// Built-in colour themes. Custom themes are merged at runtime by ThemeRegistry.
/// </summary>
public static class ThemeCatalog
{
    public const string DefaultId = "midnight-indigo";

    public static IReadOnlyList<ThemeInfo> BuiltIn { get; } = new[]
    {
        new ThemeInfo
        {
            Id = "midnight-indigo",
            DisplayName = "Midnight Indigo",
            Description = "Deep charcoal with indigo interaction and rose accent",
            BaseHex = "#28282B",
            SecondaryHex = "#6366F1",
            AccentHex = "#F43F5E",
            IsLight = false,
            OnSecondaryTextHex = "#FFFFFF",
            OnAccentTextHex = "#FFFFFF"
        },
        new ThemeInfo
        {
            Id = "ocean-depth",
            DisplayName = "Ocean Depth",
            Description = "Deep pelagic navy with coastal cyan secondary and warm coral-orange accent",
            BaseHex = "#101E28",
            SecondaryHex = "#5CC8D7",
            AccentHex = "#E8844A",
            IsLight = false,
            OnSecondaryTextHex = "#0B1922",
            OnAccentTextHex = "#1B110A"
        },
        new ThemeInfo
        {
            Id = "forest-mist",
            DisplayName = "Forest Mist",
            Description = "Deep pine charcoal with misty sage-mint secondary and calm emerald accent",
            BaseHex = "#111F18",
            SecondaryHex = "#7DD3A8",
            AccentHex = "#34B37A",
            IsLight = false,
            OnSecondaryTextHex = "#0B1B13",
            OnAccentTextHex = "#081911"
        },
        new ThemeInfo
        {
            Id = "warm-earth",
            DisplayName = "Warm Earth",
            Description = "Espresso umber base with warm sand secondary and earthy ochre-gold accent",
            BaseHex = "#261E1A",
            SecondaryHex = "#E5C1A1",
            AccentHex = "#C29B54",
            IsLight = false,
            OnSecondaryTextHex = "#211712",
            OnAccentTextHex = "#1E160C"
        },
        new ThemeInfo
        {
            Id = "arctic-glow",
            DisplayName = "Arctic Glow",
            Description = "Cool dark teal with teal secondary and soft gold accent",
            BaseHex = "#071317",
            SecondaryHex = "#02A0A0",
            AccentHex = "#FFBD65",
            IsLight = false,
            // Teal is mid; gold is bright
            OnSecondaryTextHex = "#FFFFFF",
            OnAccentTextHex = "#1A1208"
        },
        new ThemeInfo
        {
            Id = "soft-dawn",
            DisplayName = "Soft Dawn",
            Description = "Light cool grey with soft orange secondary and deep slate accent",
            BaseHex = "#F4F6F8",
            SecondaryHex = "#E8A87C",
            AccentHex = "#1E2A33",
            IsLight = true,
            OnSecondaryTextHex = "#1A120C",
            OnAccentTextHex = "#FFFFFF"
        },
        // VS Code–inspired high contrast (dark)
        new ThemeInfo
        {
            Id = "high-contrast",
            DisplayName = "High Contrast",
            Description = "Maximum contrast surfaces and borders for accessibility",
            BaseHex = "#000000",
            SecondaryHex = "#FFFFFF",
            AccentHex = "#FFFF00",
            IsLight = false,
            OnSecondaryTextHex = "#000000",
            OnAccentTextHex = "#000000"
        },
        new ThemeInfo
        {
            Id = "nordic-slate",
            DisplayName = "Nordic Slate",
            Description = "Calm dimmed slate with frost blue interaction and coral-amber accent",
            BaseHex = "#1C2128",
            SecondaryHex = "#6CB6FF",
            AccentHex = "#F0883E",
            IsLight = false,
            OnSecondaryTextHex = "#0D1520",
            OnAccentTextHex = "#1A120B"
        },
        new ThemeInfo
        {
            Id = "obsidian-violet",
            DisplayName = "Obsidian Violet",
            Description = "Deep graphite with soft lavender interaction and crisp teal accent",
            BaseHex = "#16161A",
            SecondaryHex = "#A78BFA",
            AccentHex = "#2DD4BF",
            IsLight = false,
            OnSecondaryTextHex = "#141022",
            OnAccentTextHex = "#0A1E1B"
        },
        new ThemeInfo
        {
            Id = "paper-ink",
            DisplayName = "Paper & Ink",
            Description = "Warm editorial off-white with slate blue and terracotta accent",
            BaseHex = "#FBF9F5",
            SecondaryHex = "#3B6EA5",
            AccentHex = "#D95D39",
            IsLight = true,
            OnSecondaryTextHex = "#FFFFFF",
            OnAccentTextHex = "#FFFFFF"
        },
        new ThemeInfo
        {
            Id = "matcha-sage",
            DisplayName = "Matcha Sage",
            Description = "Soft botanical light grey-green with eucalyptus and warm ochre",
            BaseHex = "#F3F6F2",
            SecondaryHex = "#2F6F5E",
            AccentHex = "#C87D28",
            IsLight = true,
            OnSecondaryTextHex = "#FFFFFF",
            OnAccentTextHex = "#FFFFFF"
        }
    };

    /// <summary>Backward-compatible alias for built-ins (includes high-contrast). </summary>
    public static IReadOnlyList<ThemeInfo> All => BuiltIn;

    public static ThemeInfo? Get(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return BuiltIn.FirstOrDefault(t =>
            string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsValidHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex) || hex.Length != 7 || hex[0] != '#')
            return false;
        for (int i = 1; i < 7; i++)
        {
            var c = hex[i];
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                return false;
        }
        return true;
    }
}
