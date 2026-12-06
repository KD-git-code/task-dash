using System.Windows.Controls;
using TaskDash.UI.ViewModels;

namespace TaskDash.UI.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        DataContext = new SettingsViewModel();
    }
}
