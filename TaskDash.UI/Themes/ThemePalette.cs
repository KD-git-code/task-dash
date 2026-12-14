using System.Windows.Media;

namespace TaskDash.UI.Themes;

/// <summary>
/// Fully resolved colour tokens for a theme. All UI code should consume these
/// (via ThemeManager resources) instead of hard-coded colours.
/// </summary>
public sealed class ThemePalette
{
    public required ThemeDefinition Definition { get; init; }

    // Core triad
    public required Color Base { get; init; }
    public required Color Secondary { get; init; }
    public required Color Accent { get; init; }

    // Surfaces
    public required Color Background { get; init; }          // Main window / page bg
    public required Color Surface { get; init; }             // Cards, panels
    public required Color SurfaceElevated { get; init; }     // Hover / elevated cards
    public required Color SurfaceSunken { get; init; }       // Inputs, recessed areas
    public required Color SidebarBackground { get; init; }

    // Borders & dividers
    public required Color Border { get; init; }
    public required Color BorderSubtle { get; init; }
    public required Color Divider { get; init; }

    // Text
    public required Color TextPrimary { get; init; }
    public required Color TextSecondary { get; init; }
    public required Color TextMuted { get; init; }
    public required Color TextOnAccent { get; init; }
    public required Color TextOnSecondary { get; init; }
    public required Color TextOnSidebar { get; init; }
    public required Color TextOnSidebarMuted { get; init; }

    // Interactive
    public required Color SecondaryHover { get; init; }
    public required Color AccentHover { get; init; }
    public required Color NavActiveBackground { get; init; }
    public required Color NavHoverBackground { get; init; }
    public required Color NavActiveForeground { get; init; }

    // Semantic
    public required Color Success { get; init; }
    public required Color Warning { get; init; }
    public required Color Danger { get; init; }
    public required Color Info { get; init; }

    // Progress / charts helper
    public required Color ProgressTrack { get; init; }
}
