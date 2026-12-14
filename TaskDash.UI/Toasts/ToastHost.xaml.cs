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
        // Cap visible toast stack at 4
        while (ToastList.Items.Count >= 4)
            ToastList.Items.RemoveAt(0);

        var accentKey = req.Kind switch
        {
            ToastKind.Success => "Theme.Success",
            ToastKind.Warning => "Theme.Warning",
            _ => "Theme.Secondary"
        };

        var card = new Border
        {
            Background = TryBrush("Theme.SurfaceElevated", Brushes.DimGray),
            BorderBrush = TryBrush("Theme.Border", Brushes.Gray),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 0, 8),
            MinWidth = 250,
            MaxWidth = 360,
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, 12),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 14, ShadowDepth = 3, Opacity = 0.28
            }
        };

        var outer = new Grid();
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var stripe = new Border
        {
            Background = TryBrush(accentKey, Brushes.CornflowerBlue),
            CornerRadius = new CornerRadius(10, 0, 0, 10)
        };
        Grid.SetColumn(stripe, 0);
        outer.Children.Add(stripe);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(req.DurationMs) };
        var dismissed = false;

        async Task DismissAsync()
        {
            if (dismissed) return;
            dismissed = true;
            timer.Stop();
            if (_motion != null)
                await _motion.FadeAndTranslateAsync(card, 1, 0, 0, 8, 140);
            ToastList.Items.Remove(card);
        }

        var panel = new DockPanel { Margin = new Thickness(12, 10, 12, 10) };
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
                timer.Stop();
                try { await req.Action(); } catch { }
                await DismissAsync();
            };
            panel.Children.Add(btn);
        }

        var text = new TextBlock
        {
            Text = req.Message,
            TextWrapping = TextWrapping.Wrap,
            Foreground = TryBrush("Theme.TextPrimary", Brushes.White),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(text);
        Grid.SetColumn(panel, 1);
        outer.Children.Add(panel);
        card.Child = outer;
        ToastList.Items.Add(card);

        if (_motion != null)
            await _motion.FadeAndTranslateAsync(card, 0, 1, 12, 0, 160);
        else
            card.Opacity = 1;

        timer.Tick += async (_, _) => await DismissAsync();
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
