using System.Windows;
using TaskDash.Domain.Entities;

namespace TaskDash.UI.Windows;

public partial class DayTasksWindow : Window
{
    public DayTasksWindow(DateTime day, IEnumerable<TaskInstance> instances)
    {
        InitializeComponent();
        HeaderText.Text = day.ToString("dddd, d MMMM yyyy");

        var list = instances.ToList();
        var completed = list
            .Where(i => i.Status == CompletionStatus.Completed)
            .Select(i => "✓ " + i.Task.Title)
            .ToList();
        var incomplete = list
            .Where(i => i.Status != CompletionStatus.Completed)
            .Select(i =>
            {
                var mark = i.Status == CompletionStatus.Overdue ? "! " :
                           i.Status == CompletionStatus.Skipped ? "– " : "· ";
                return mark + i.Task.Title + " (" + i.Status + ")";
            })
            .ToList();

        CompletedList.ItemsSource = completed;
        IncompleteList.ItemsSource = incomplete;
        EmptyCompleted.Visibility = completed.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyIncomplete.Visibility = incomplete.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
