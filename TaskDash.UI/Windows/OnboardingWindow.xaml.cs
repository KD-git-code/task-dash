using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Motion;
using TaskDash.UI.Themes;

namespace TaskDash.UI.Windows;

/// <summary>
/// Light 4-step introduction wizard shown on first launch and replayable from Settings -> App Guide.
/// Cancellable anytime via Skip or Esc.
/// </summary>
public partial class OnboardingWindow : Window
{
    private const int TotalSteps = 4;
    private int _step;
    private readonly bool _isReplay;

    public OnboardingWindow(bool isReplay = false)
    {
        InitializeComponent();
        _isReplay = isReplay;
        Loaded += async (_, _) =>
        {
            RenderStep();
            try
            {
                var motion = App.Services.GetService<IMotionService>();
                if (motion is { EffectiveEnabled: true })
                {
                    RootFrame.Opacity = 0;
                    await Task.WhenAll(
                        motion.DialogOpacityAsync(RootFrame, 0, 1, 140),
                        motion.DialogScaleAsync(RootFrame, 0.97, 1.0, 140));
                }
            }
            catch { RootFrame.Opacity = 1; }
        };
    }

    private void RenderStep()
    {
        StepContainer.Children.Clear();
        StepContainer.Children.Add(_step switch
        {
            0 => BuildWelcomeStep(),
            1 => BuildThemeStep(),
            2 => BuildWorkflowStep(),
            _ => BuildSafetyStep()
        });

        BackBtn.Visibility = _step > 0 ? Visibility.Visible : Visibility.Collapsed;
        NextBtn.Content = _step == TotalSteps - 1 ? "Get Started" : "Next →";
        SkipBtn.Content = _isReplay ? "Close" : "Skip";

        DotsPanel.Children.Clear();
        for (int i = 0; i < TotalSteps; i++)
        {
            DotsPanel.Children.Add(new Ellipse
            {
                Width = i == _step ? 10 : 7,
                Height = i == _step ? 10 : 7,
                Margin = new Thickness(4, 0, 4, 0),
                Fill = (Brush)FindResource(i == _step ? "Theme.Accent" : "Theme.Border")
            });
        }
    }

    private UIElement BuildWelcomeStep()
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock
        {
            Text = "Welcome to TaskDash",
            Style = (Style)FindResource("Text.PageTitle"),
            Margin = new Thickness(0, 0, 0, 10)
        });
        sp.Children.Add(new TextBlock
        {
            Text = "A calm, local-first personal task dashboard built for daily focus. No accounts, no cloud, no telemetry — your tasks stay strictly on your machine.",
            Style = (Style)FindResource("Text.Body"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 22,
            Margin = new Thickness(0, 0, 0, 18)
        });

        var card = new Border { Style = (Style)FindResource("Card"), Padding = new Thickness(16) };
        var bullets = new StackPanel();
        foreach (var line in new[]
        {
            "• Today, Tasks, Planning, Calendar & Analytics in one fast workspace",
            "• Built-in Focus Timer that logs actual minutes automatically",
            "• Right-side Task Inspector, drag-and-drop scheduling, and routine packs",
            "• Quiet system tray reminders with Ctrl+Shift+T instant restore"
        })
        {
            bullets.Children.Add(new TextBlock
            {
                Text = line,
                Style = (Style)FindResource("Text.Secondary"),
                Margin = new Thickness(0, 3, 0, 3),
                TextWrapping = TextWrapping.Wrap
            });
        }
        card.Child = bullets;
        sp.Children.Add(card);
        return sp;
    }

    private UIElement BuildThemeStep()
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = "Pick your vibe",
            Style = (Style)FindResource("Text.PageTitle"),
            Margin = new Thickness(0, 0, 0, 6)
        });
        sp.Children.Add(new TextBlock
        {
            Text = "Click any theme below to preview it live. You can switch anytime in Settings or via Ctrl+K.",
            Style = (Style)FindResource("Text.Secondary"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14)
        });

        var wrap = new WrapPanel();
        foreach (var def in ThemeManager.AllThemes.Take(8))
        {
            var id = def.Id;
            var btn = new Button
            {
                Style = (Style)FindResource("BtnGhost"),
                Width = 114,
                Padding = new Thickness(8, 8, 8, 8),
                Margin = new Thickness(0, 0, 8, 8),
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            var inner = new StackPanel();
            var swatches = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            foreach (var hex in new[] { def.BaseHex, def.SecondaryHex, def.AccentHex })
            {
                swatches.Children.Add(new Border
                {
                    Width = 16, Height = 16, CornerRadius = new CornerRadius(4),
                    Margin = new Thickness(0, 0, 4, 0),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!)
                });
            }
            inner.Children.Add(swatches);
            inner.Children.Add(new TextBlock
            {
                Text = def.DisplayName,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = (Brush)FindResource("Theme.TextPrimary")
            });
            btn.Content = inner;
            btn.Click += async (_, _) =>
            {
                ThemeManager.SetTheme(id);
                try
                {
                    var settings = App.Services.GetRequiredService<ISettingsService>();
                    var s = await settings.GetAsync();
                    s.ThemeId = id;
                    await settings.SaveAsync(s);
                }
                catch { }
            };
            wrap.Children.Add(btn);
        }

        sp.Children.Add(new ScrollViewer { Content = wrap, MaxHeight = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        return sp;
    }

    private UIElement BuildWorkflowStep()
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock
        {
            Text = "Fast, keyboard-friendly flow",
            Style = (Style)FindResource("Text.PageTitle"),
            Margin = new Thickness(0, 0, 0, 8)
        });
        sp.Children.Add(new TextBlock
        {
            Text = "Use the Quick-Add bar on Today with inline smart syntax:",
            Style = (Style)FindResource("Text.Secondary"),
            Margin = new Thickness(0, 0, 0, 8)
        });

        var codeCard = new Border
        {
            Background = (Brush)FindResource("Theme.SurfaceSunken"),
            BorderBrush = (Brush)FindResource("Theme.Accent"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 14)
        };
        codeCard.Child = new TextBlock
        {
            Text = "Workout tomorrow 7am #fitness !high ~45m",
            FontFamily = new FontFamily("Consolas"),
            FontSize = 13,
            Foreground = (Brush)FindResource("Theme.TextPrimary")
        };
        sp.Children.Add(codeCard);

        var card = new Border { Style = (Style)FindResource("Card"), Padding = new Thickness(14) };
        var shortcuts = new StackPanel();
        foreach (var (key, desc) in new[]
        {
            ("Ctrl+K", "Open Command Palette (jump views, switch themes, add tasks)"),
            ("1 – 6", "Switch between Today, Tasks, Planning, Calendar, Analytics, Settings"),
            ("↑ / ↓ · Space · Enter", "Navigate rows, complete task, or toggle Task Inspector"),
            ("N / F", "New Task dialog  /  Jump to Tasks search")
        })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            row.Children.Add(new TextBlock
            {
                Text = key, FontWeight = FontWeights.SemiBold, Width = 140,
                Foreground = (Brush)FindResource("Theme.Accent"), FontSize = 12.5
            });
            row.Children.Add(new TextBlock
            {
                Text = desc, Style = (Style)FindResource("Text.Secondary"), FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap, MaxWidth = 310
            });
            shortcuts.Children.Add(row);
        }
        card.Child = shortcuts;
        sp.Children.Add(card);
        return sp;
    }

    private UIElement BuildSafetyStep()
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock
        {
            Text = "Private, resilient, and yours",
            Style = (Style)FindResource("Text.PageTitle"),
            Margin = new Thickness(0, 0, 0, 10)
        });
        sp.Children.Add(new TextBlock
        {
            Text = "Your data is stored locally in SQLite with WAL crash safety, startup integrity checks, and automatic JSON backups.",
            Style = (Style)FindResource("Text.Body"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 22,
            Margin = new Thickness(0, 0, 0, 14)
        });

        var card = new Border { Style = (Style)FindResource("Card"), Padding = new Thickness(16) };
        var list = new StackPanel();
        foreach (var line in new[]
        {
            "• Optional SQLCipher + Windows DPAPI encryption in Settings → Data & Security",
            "• Pick your own backup folder or import .ics / JSON files anytime",
            "• Replay this guide anytime from Settings → About → Open App Guide"
        })
        {
            list.Children.Add(new TextBlock
            {
                Text = line,
                Style = (Style)FindResource("Text.Secondary"),
                Margin = new Thickness(0, 3, 0, 3),
                TextWrapping = TextWrapping.Wrap
            });
        }
        card.Child = list;
        sp.Children.Add(card);
        return sp;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 0)
        {
            _step--;
            RenderStep();
        }
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step < TotalSteps - 1)
        {
            _step++;
            RenderStep();
            return;
        }
        await MarkCompletedAndCloseAsync();
    }

    private async void Skip_Click(object sender, RoutedEventArgs e)
    {
        await MarkCompletedAndCloseAsync();
    }

    private async Task MarkCompletedAndCloseAsync()
    {
        if (!_isReplay)
        {
            try
            {
                var settings = App.Services.GetRequiredService<ISettingsService>();
                var s = await settings.GetAsync();
                if (!s.HasCompletedOnboarding)
                {
                    s.HasCompletedOnboarding = true;
                    await settings.SaveAsync(s);
                }
            }
            catch { }
        }
        Close();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _ = MarkCompletedAndCloseAsync();
        }
    }
}
