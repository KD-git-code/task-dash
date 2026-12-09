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
}
