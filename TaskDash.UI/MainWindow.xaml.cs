using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Views;

namespace TaskDash.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        NavigateToToday();
    }

    private void NavigateToToday()
    {
        ContentArea.Content = new TodayView();
    }

    private void NavToday_Click(object sender, RoutedEventArgs e) => NavigateToToday();
    private void NavTasks_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new TextBlock { Text = "Tasks view (MVP placeholder)", FontSize = 18, Margin = new Thickness(20) };
    }
    private void NavAnalytics_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new TextBlock { Text = "Analytics view (MVP placeholder)", FontSize = 18, Margin = new Thickness(20) };
    }
    private void NavSettings_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new TextBlock { Text = "Settings view (MVP placeholder)", FontSize = 18, Margin = new Thickness(20) };
    }
}
