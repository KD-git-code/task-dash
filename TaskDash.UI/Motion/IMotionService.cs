using System.Windows;
using System.Windows.Media;

namespace TaskDash.UI.Motion;

/// <summary>
/// Single motion entry-point. All UI animation goes through here so reduced-motion
/// and timings stay consistent. Internals may use WPF Storyboards and/or AnimationRx.
/// </summary>
public interface IMotionService
{
    bool Enabled { get; set; }
    /// <summary>True only when both app animations and OS ClientAreaAnimation are enabled.</summary>
    bool EffectiveEnabled { get; }

    Task FadeAsync(UIElement element, double from, double to, int ms = 150);
    Task TranslateAsync(UIElement element, double fromX, double toX, double fromY, double toY, int ms = 150);
    Task FadeAndTranslateAsync(UIElement element, double fromOpacity, double toOpacity, double fromY, double toY, int ms = 160);
    Task WaveFlashAsync(FrameworkElement element, Color flashColor, int ms = 420);
    Task DialogOpacityAsync(UIElement element, double from, double to, int ms = 140);
    Task DialogScaleAsync(UIElement element, double from, double to, int ms = 140);
}
