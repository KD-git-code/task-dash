using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TaskDash.UI.Views;
using TaskDash.UI.Windows;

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

    private void NavCalendar_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = new CalendarView();

    private void NavAnalytics_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = new AnalyticsView();

    private void NavSettings_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = new SettingsView();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.N:
                    var win = new AddTaskWindow { Owner = this };
                    if (win.ShowDialog() == true && ContentArea.Content is TodayView tv)
                    {
                        // refresh today if visible - recreate
                        ContentArea.Content = new TodayView();
                    }
                    else if (ContentArea.Content is TasksView)
                        ContentArea.Content = new TasksView();
                    e.Handled = true;
                    break;
                case Key.D1:
                case Key.NumPad1:
                    NavigateToToday();
                    e.Handled = true;
                    break;
                case Key.D2:
                case Key.NumPad2:
                    ContentArea.Content = new TasksView();
                    e.Handled = true;
                    break;
                case Key.D3:
                case Key.NumPad3:
                    ContentArea.Content = new CalendarView();
                    e.Handled = true;
                    break;
                case Key.D4:
                case Key.NumPad4:
                    ContentArea.Content = new AnalyticsView();
                    e.Handled = true;
                    break;
                case Key.D5:
                case Key.NumPad5:
                    ContentArea.Content = new SettingsView();
                    e.Handled = true;
                    break;
                case Key.F:
                    ContentArea.Content = new TasksView();
                    e.Handled = true;
                    break;
            }
        }
        else if (e.Key == Key.Escape)
        {
            // close any open dialog is handled by dialog itself
        }
    }
}
