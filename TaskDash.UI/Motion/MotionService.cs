using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TaskDash.UI.Motion;

/// <summary>
/// Central motion primitives. Storyboard-backed for reliability; structure mirrors
/// ThemeManager (one place to change easing/duration). AnimationRx can replace
/// individual methods later without touching call sites.
/// </summary>
public sealed class MotionService : IMotionService
{
    public bool Enabled { get; set; } = true;
    public bool EffectiveEnabled => Enabled && SystemParameters.ClientAreaAnimation;

    public Task FadeAsync(UIElement element, double from, double to, int ms = 150)
    {
        if (element == null) return Task.CompletedTask;
        if (!EffectiveEnabled) { element.Opacity = to; return Task.CompletedTask; }
        return AnimateDouble(element, UIElement.OpacityProperty, from, to, ms);
    }

    public Task TranslateAsync(UIElement element, double fromX, double toX, double fromY, double toY, int ms = 150)
    {
        EnsureTranslate(element, out var tt);
        if (!EffectiveEnabled)
        {
            tt.X = toX; tt.Y = toY;
            return Task.CompletedTask;
        }
        return Task.WhenAll(
            AnimateDouble(tt, TranslateTransform.XProperty, fromX, toX, ms),
            AnimateDouble(tt, TranslateTransform.YProperty, fromY, toY, ms));
    }

    public async Task FadeAndTranslateAsync(UIElement element, double fromOpacity, double toOpacity, double fromY, double toY, int ms = 160)
    {
        EnsureTranslate(element, out var tt);
        if (!EffectiveEnabled)
        {
            element.Opacity = toOpacity;
            tt.Y = toY;
            return;
        }
        await Task.WhenAll(
            AnimateDouble(element, UIElement.OpacityProperty, fromOpacity, toOpacity, ms),
            AnimateDouble(tt, TranslateTransform.YProperty, fromY, toY, ms));
    }

    public Task DialogOpacityAsync(UIElement element, double from, double to, int ms = 140)
        => FadeAsync(element, from, to, ms);

    public Task DialogScaleAsync(UIElement element, double from, double to, int ms = 140)
    {
        if (element is not FrameworkElement fe) return Task.CompletedTask;
        var scale = fe.RenderTransform as ScaleTransform;
        if (scale == null || fe.RenderTransform is not TransformGroup)
        {
            scale = new ScaleTransform(from, from);
            var group = new TransformGroup();
            group.Children.Add(scale);
            if (fe.RenderTransform is TranslateTransform tt)
                group.Children.Add(tt);
            else
                group.Children.Add(new TranslateTransform());
            fe.RenderTransform = group;
            fe.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        }
        if (!EffectiveEnabled) { scale.ScaleX = to; scale.ScaleY = to; return Task.CompletedTask; }
        return Task.WhenAll(
            AnimateDouble(scale, ScaleTransform.ScaleXProperty, from, to, ms),
            AnimateDouble(scale, ScaleTransform.ScaleYProperty, from, to, ms));
    }

    public Task WaveFlashAsync(FrameworkElement element, Color flashColor, int ms = 420)
    {
        if (element == null || !EffectiveEnabled) return Task.CompletedTask;

        var tcs = new TaskCompletionSource();
        if (element is System.Windows.Controls.Border targetBorder)
        {
            var anim = new ColorAnimation
            {
                From = flashColor,
                To = Color.FromArgb(0, flashColor.R, flashColor.G, flashColor.B),
                Duration = TimeSpan.FromMilliseconds(ms),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            var brush = new SolidColorBrush(flashColor);
            targetBorder.BorderBrush = brush;
            anim.Completed += (_, _) =>
            {
                try { targetBorder.ClearValue(System.Windows.Controls.Border.BorderBrushProperty); } catch { }
                tcs.TrySetResult();
            };
            brush.BeginAnimation(SolidColorBrush.ColorProperty, anim);
            return tcs.Task;
        }

        if (element is System.Windows.Controls.Control targetControl)
        {
            var anim = new ColorAnimation
            {
                From = flashColor,
                To = Color.FromArgb(0, flashColor.R, flashColor.G, flashColor.B),
                Duration = TimeSpan.FromMilliseconds(ms),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            var brush = new SolidColorBrush(flashColor);
            targetControl.BorderBrush = brush;
            anim.Completed += (_, _) =>
            {
                try { targetControl.ClearValue(System.Windows.Controls.Control.BorderBrushProperty); } catch { }
                tcs.TrySetResult();
            };
            brush.BeginAnimation(SolidColorBrush.ColorProperty, anim);
            return tcs.Task;
        }

        return Task.CompletedTask;
    }

    private static void EnsureTranslate(UIElement element, out TranslateTransform tt)
    {
        if (element.RenderTransform is TranslateTransform existing)
        {
            tt = existing;
            return;
        }
        if (element.RenderTransform is TransformGroup g)
        {
            foreach (var c in g.Children)
                if (c is TranslateTransform t) { tt = t; return; }
            tt = new TranslateTransform();
            g.Children.Add(tt);
            return;
        }
        tt = new TranslateTransform();
        element.RenderTransform = tt;
    }

    private static Task AnimateDouble(DependencyObject target, DependencyProperty dp, double from, double to, int ms)
    {
        var tcs = new TaskCompletionSource();
        var anim = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = TimeSpan.FromMilliseconds(Math.Max(1, ms)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        anim.Completed += (_, _) => tcs.TrySetResult();

        // UIElement and Animatable both expose BeginAnimation, but do not share a useful base for it.
        if (target is UIElement uie)
            uie.BeginAnimation(dp, anim);
        else if (target is Animatable animatable)
            animatable.BeginAnimation(dp, anim);
        else
            tcs.TrySetResult();

        return tcs.Task;
    }
}
