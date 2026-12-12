using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TaskDash.UI.Motion;

namespace TaskDash.UI.Toasts;

public partial class ToastHost : UserControl
{
    private IMotionService? _motion;
    private string _position = "bottom-right";

    public ToastHost()
    {
        InitializeComponent();
    }

    public void Attach(IToastService toasts, IMotionService motion, string position)
    {
        _motion = motion;
        _position = position;
        toasts.Published += OnPublished;
    }

    public void SetPosition(string position) => _position = position;

    private void OnPublished(ToastRequest req)
    {
        Dispatcher.Invoke(() => _ = ShowToastAsync(req));
    }

    private async Task ShowToastAsync(ToastRequest req)
    {
        var card = new Border
        {
            Background = TryBrush("Theme.SurfaceElevated", Brushes.DimGray),
            BorderBrush = TryBrush("Theme.Border", Brushes.Gray),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8),
            MinWidth = 240,
            MaxWidth = 360,
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, 12),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 12, ShadowDepth = 2, Opacity = 0.35
            }
        };

        var panel = new DockPanel();
        if (!string.IsNullOrEmpty(req.ActionLabel) && req.Action != null)
        {
            var btn = new Button
            {
                Content = req.ActionLabel,
                Style = TryStyle("BtnSecondary"),
                Margin = new Thickness(12, 0, 0, 0),
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 12
            };
            DockPanel.SetDock(btn, Dock.Right);
            btn.Click += async (_, _) =>
            {
                try { await req.Action(); } catch { }
                ToastList.Items.Remove(card);
            };
            panel.Children.Add(btn);
        }

        var text = new TextBlock
        {
            Text = req.Message,
            TextWrapping = TextWrapping.Wrap,
            Foreground = TryBrush("Theme.TextPrimary", Brushes.White),
            VerticalAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(text);
        card.Child = panel;
        ToastList.Items.Add(card);

        if (_motion != null)
            await _motion.FadeAndTranslateAsync(card, 0, 1, 12, 0, 160);
        else
            card.Opacity = 1;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(req.DurationMs) };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            if (_motion != null)
                await _motion.FadeAndTranslateAsync(card, 1, 0, 0, 8, 140);
            ToastList.Items.Remove(card);
        };
        timer.Start();
    }

    private static Brush TryBrush(string key, Brush fallback)
    {
        try
        {
            if (System.Windows.Application.Current?.Resources[key] is Brush b) return b;
        }
        catch { }
        return fallback;
    }

    private static Style? TryStyle(string key)
    {
        try
        {
            return System.Windows.Application.Current?.Resources[key] as Style;
        }
        catch { return null; }
    }
}
