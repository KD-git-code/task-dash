using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.UI.Commands;
using TaskDash.UI.Motion;

namespace TaskDash.UI.Windows;

public partial class CommandPaletteWindow : Window
{
    private readonly CommandPaletteService _commands;
    private bool _closing;

    public CommandPaletteWindow(CommandPaletteService commands)
    {
        InitializeComponent();
        _commands = commands;
        Loaded += async (_, _) =>
        {
            try
            {
                Refresh("");
                SearchBox.Focus();
                Keyboard.Focus(SearchBox);
                if (App.Services.GetService<IMotionService>() is { EffectiveEnabled: true } motion
                    && Content is UIElement el)
                {
                    await motion.DialogOpacityAsync(el, 0, 1, 110);
                }
            }
            catch { }
        };
    }

    private void SafeClose(bool focusOwner = false)
    {
        if (_closing) return;
        _closing = true;
        var owner = Owner;
        try { Close(); } catch { }
        if (focusOwner && owner != null && owner.IsVisible)
        {
            try { owner.Activate(); } catch { }
        }
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (_closing) return;
        // Defer Close() out of Deactivated so WPF finishes activating the clicked window
        // instead of dropping/minimizing the Owner window.
        Dispatcher.BeginInvoke(() => SafeClose(focusOwner: false), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void Refresh(string q)
    {
        ResultList.ItemsSource = _commands.Search(q);
        if (ResultList.Items.Count > 0)
            ResultList.SelectedIndex = 0;
    }

    private void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        => Refresh(SearchBox.Text);

    private async void RunSelected()
    {
        if (_closing) return;
        if (ResultList.SelectedItem is not AppCommand cmd) return;
        SafeClose();
        try
        {
            await cmd.Execute();
        }
        catch { }
    }

    private void ResultList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => RunSelected();

    private void ResultList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // Single left-click confirms the item under the cursor (same as Enter).
        if (e.OriginalSource is DependencyObject src)
        {
            var item = ItemsControl.ContainerFromElement(ResultList, src) as ListBoxItem;
            if (item != null)
            {
                item.IsSelected = true;
                e.Handled = true;
                RunSelected();
            }
        }
    }

    private void ResultList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; RunSelected(); }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            SafeClose(focusOwner: true);
            return;
        }
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            RunSelected();
            return;
        }
        if (e.Key == Key.Down && ResultList.SelectedIndex < ResultList.Items.Count - 1)
        {
            ResultList.SelectedIndex++;
            ResultList.ScrollIntoView(ResultList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && ResultList.SelectedIndex > 0)
        {
            ResultList.SelectedIndex--;
            ResultList.ScrollIntoView(ResultList.SelectedItem);
            e.Handled = true;
        }
    }
}
