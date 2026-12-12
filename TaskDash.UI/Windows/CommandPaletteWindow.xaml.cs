using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TaskDash.UI.Commands;

namespace TaskDash.UI.Windows;

public partial class CommandPaletteWindow : Window
{
    private readonly CommandPaletteService _commands;

    public CommandPaletteWindow(CommandPaletteService commands)
    {
        InitializeComponent();
        _commands = commands;
        Loaded += (_, _) =>
        {
            Refresh("");
            SearchBox.Focus();
        };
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
        if (ResultList.SelectedItem is not AppCommand cmd) return;
        Close();
        await cmd.Execute();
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

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        if (e.Key == Key.Enter) { RunSelected(); e.Handled = true; }
        if (e.Key == Key.Down && ResultList.SelectedIndex < ResultList.Items.Count - 1)
        {
            ResultList.SelectedIndex++;
            e.Handled = true;
        }
        if (e.Key == Key.Up && ResultList.SelectedIndex > 0)
        {
            ResultList.SelectedIndex--;
            e.Handled = true;
        }
    }
}
