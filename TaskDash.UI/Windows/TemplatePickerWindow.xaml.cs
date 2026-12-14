using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Windows;

public partial class TemplatePickerWindow : Window
{
    private readonly ITemplateService _templates;

    public TemplatePickerWindow()
    {
        InitializeComponent();
        _templates = App.Services.GetRequiredService<ITemplateService>();
        Loaded += (_, _) => RenderPacks();
    }

    private void RenderPacks()
    {
        PacksPanel.Children.Clear();
        var packs = _templates.GetAllPacks();

        foreach (var pack in packs)
        {
            var card = new Border
            {
                Style = (Style)FindResource("Card"),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var stack = new StackPanel();
            var header = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 6) };
            header.Children.Add(new TextBlock
            {
                Text = pack.Name,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Theme.TextPrimary"),
                VerticalAlignment = VerticalAlignment.Center
            });

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(actions, Dock.Right);

            if (!pack.IsBuiltIn)
            {
                var delBtn = new Button
                {
                    Content = "Delete",
                    Style = (Style)FindResource("BtnGhost"),
                    Padding = new Thickness(8, 4, 8, 4),
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                var idCopy = pack.Id;
                delBtn.Click += async (_, _) =>
                {
                    await _templates.DeleteCustomPackAsync(idCopy);
                    RenderPacks();
                };
                actions.Children.Add(delBtn);
            }

            var addBtn = new Button
            {
                Content = $"+ Add ({pack.Items.Count})",
                Style = (Style)FindResource("BtnPrimary"),
                Padding = new Thickness(12, 5, 12, 5),
                FontSize = 12
            };
            var packCopy = pack;
            addBtn.Click += async (_, _) =>
            {
                var count = await _templates.InstantiatePackAsync(packCopy.Id, DateTime.Today);
                AppEvents.RaiseDataChanged();
                App.Services.GetService<IToastService>()?.Success($"Added {count} task(s) from \"{packCopy.Name}\"");
                DialogResult = true;
                Close();
            };
            actions.Children.Add(addBtn);
            header.Children.Add(actions);
            stack.Children.Add(header);

            if (!string.IsNullOrWhiteSpace(pack.Description))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = pack.Description,
                    Style = (Style)FindResource("Text.Meta"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 6)
                });
            }

            foreach (var item in pack.Items.Take(5))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "· " + item.Title + (item.EstimatedMinutes is > 0 ? $" ({item.EstimatedMinutes}m)" : ""),
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Theme.TextSecondary"),
                    Margin = new Thickness(4, 1, 0, 1)
                });
            }

            card.Child = stack;
            PacksPanel.Children.Add(card);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }
}
