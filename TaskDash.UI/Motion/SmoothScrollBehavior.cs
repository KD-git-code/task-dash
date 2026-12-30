using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.UI.Motion;

namespace TaskDash.UI.Motion;

/// <summary>
/// Attached behavior providing smooth, frame-interpolated mouse-wheel scrolling
/// on any WPF ScrollViewer. Automatically respects reduced-motion settings and
/// unhooks CompositionTarget.Rendering when idle (zero background CPU).
/// </summary>
public static class SmoothScrollBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(SmoothScrollBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached("State", typeof(ScrollState), typeof(SmoothScrollBehavior));

    private sealed class ScrollState
    {
        public double TargetOffset;
        public bool IsAnimating;
        public EventHandler? RenderHandler;
    }

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer sv) return;
        if ((bool)e.NewValue)
        {
            sv.PreviewMouseWheel += OnPreviewMouseWheel;
            sv.Unloaded += OnUnloaded;
        }
        else
        {
            sv.PreviewMouseWheel -= OnPreviewMouseWheel;
            sv.Unloaded -= OnUnloaded;
            StopAnimation(sv);
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ScrollViewer sv)
            StopAnimation(sv);
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer sv || sv.ScrollableHeight <= 0) return;

        // Respect reduced motion
        var motion = App.Services?.GetService<IMotionService>();
        if (motion is { EffectiveEnabled: false }) return;

        // Let nested scrollable controls (e.g. multi-line TextBox) handle wheel if they can scroll
        if (e.OriginalSource is DependencyObject src)
        {
            var cur = src;
            while (cur != null && cur != sv)
            {
                if (cur is ScrollViewer inner && inner.ScrollableHeight > 0)
                    return;
                cur = cur is Visual or System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(cur)
                    : LogicalTreeHelper.GetParent(cur);
            }
        }

        e.Handled = true;

        var state = sv.GetValue(StateProperty) as ScrollState;
        if (state == null)
        {
            state = new ScrollState { TargetOffset = sv.VerticalOffset };
            sv.SetValue(StateProperty, state);
        }

        if (!state.IsAnimating)
            state.TargetOffset = sv.VerticalOffset;

        // Smooth step (~78px per notch)
        double step = -e.Delta * 0.65;
        state.TargetOffset = Math.Clamp(state.TargetOffset + step, 0, sv.ScrollableHeight);

        if (!state.IsAnimating)
        {
            state.IsAnimating = true;
            state.RenderHandler = (_, _) =>
            {
                var current = sv.VerticalOffset;
                var diff = state.TargetOffset - current;
                if (Math.Abs(diff) < 0.6)
                {
                    sv.ScrollToVerticalOffset(state.TargetOffset);
                    StopAnimation(sv);
                    return;
                }
                sv.ScrollToVerticalOffset(current + diff * 0.22);
            };
            CompositionTarget.Rendering += state.RenderHandler;
        }
    }

    private static void StopAnimation(ScrollViewer sv)
    {
        if (sv.GetValue(StateProperty) is ScrollState { IsAnimating: true } state)
        {
            state.IsAnimating = false;
            if (state.RenderHandler != null)
            {
                CompositionTarget.Rendering -= state.RenderHandler;
                state.RenderHandler = null;
            }
        }
    }
}
