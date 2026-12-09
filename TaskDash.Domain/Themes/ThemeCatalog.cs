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
}

/// <summary>
/// Canonical list of built-in colour themes. UI ThemeManager consumes this.
/// </summary>
public static class ThemeCatalog
{
    public const string DefaultId = "midnight-indigo";

    public static IReadOnlyList<ThemeInfo> All { get; } = new[]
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
            BaseHex = "#F2F5F7",
            SecondaryHex = "#FFB347",
            AccentHex = "#1E2A33",
            IsLight = true
        }
    };

    public static ThemeInfo? Get(string id)
        => All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
}
