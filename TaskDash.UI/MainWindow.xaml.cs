using System.Windows;
using System.Windows.Controls;
using TaskDash.UI.Views;

namespace TaskDash.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        NavigateToToday();
    }

    private void NavigateToToday() => ContentArea.Content = new TodayView();

    private void NavToday_Click(object sender, RoutedEventArgs e) => NavigateToToday();

    private void NavTasks_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = new TasksView();

    private void NavAnalytics_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = new AnalyticsView();

    private void NavSettings_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = new SettingsView();
}
