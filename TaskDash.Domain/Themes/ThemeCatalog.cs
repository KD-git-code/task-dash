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
            IsLight = false
        },
        new ThemeInfo
        {
            Id = "ocean-depth",
            DisplayName = "Ocean Depth",
            Description = "Near-black navy with cyan secondary and vivid orange accent",
            BaseHex = "#04141E",
            SecondaryHex = "#64DBE8",
            AccentHex = "#FF6D04",
            IsLight = false
        },
        new ThemeInfo
        {
            Id = "forest-mist",
            DisplayName = "Forest Mist",
            Description = "Deep forest with mint secondary and emerald accent",
            BaseHex = "#04190E",
            SecondaryHex = "#C5FFDC",
            AccentHex = "#00CD77",
            IsLight = false
        },
        new ThemeInfo
        {
            Id = "warm-earth",
            DisplayName = "Warm Earth",
            Description = "Warm brown base with soft cream secondary and olive accent",
            BaseHex = "#3B2A22",
            SecondaryHex = "#FFE1CB",
            AccentHex = "#888153",
            IsLight = false
        },
        new ThemeInfo
        {
            Id = "arctic-glow",
            DisplayName = "Arctic Glow",
            Description = "Cool dark teal with teal secondary and soft gold accent",
            BaseHex = "#071317",
            SecondaryHex = "#02A0A0",
            AccentHex = "#FFBD65",
            IsLight = false
        },
        new ThemeInfo
        {
            Id = "soft-dawn",
            DisplayName = "Soft Dawn",
            Description = "Light cool grey with soft orange secondary and deep slate accent",
            BaseHex = "#F4F6F8",
            SecondaryHex = "#E8A87C",
            AccentHex = "#1E2A33",
            IsLight = true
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
            IsLight = false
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
