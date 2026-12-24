using System.Windows.Controls;
using System.Windows.Input;
using TaskDash.UI.ViewModels;

namespace TaskDash.UI.Views;

public partial class SettingsView : UserControl
{
    private readonly SettingsViewModel _vm;

    public SettingsView()
    {
        InitializeComponent();
        _vm = new SettingsViewModel();
        DataContext = _vm;
    }

    private void ThemeCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is System.Windows.FrameworkElement { Tag: string themeId })
        {
            _vm.SelectTheme(themeId);
        }
    }

    private void ThemeCard_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space && sender is System.Windows.FrameworkElement { Tag: string themeId })
        {
            _vm.SelectTheme(themeId);
            e.Handled = true;
        }
    }

    private void DeleteCustomTheme_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is System.Windows.FrameworkElement { Tag: string themeId })
            _vm.DeleteCustomTheme(themeId);
    }
}
