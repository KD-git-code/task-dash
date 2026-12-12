namespace TaskDash.UI.Themes;

/// <summary>
/// Named colour set: base (environment), secondary (interaction/hierarchy), accent (emphasis).
/// </summary>
public sealed class ThemeDefinition
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required string BaseHex { get; init; }
    public required string SecondaryHex { get; init; }
    public required string AccentHex { get; init; }

    /// <summary>True when base is light (high luminance).</summary>
    public bool IsLight { get; init; }

    /// <summary>Optional explicit label colour on Secondary fills.</summary>
    public string? OnSecondaryTextHex { get; init; }

    /// <summary>Optional explicit label colour on Accent fills.</summary>
    public string? OnAccentTextHex { get; init; }
}
