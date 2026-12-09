using System.Windows;
using TaskDash.Domain.Entities;

namespace TaskDash.UI.Windows;

public partial class RecurrenceScopeDialog : Window
{
    public RecurrenceEditScope SelectedScope { get; private set; } = RecurrenceEditScope.ThisOccurrenceOnly;

    public RecurrenceScopeDialog(string? prompt = null, bool isDelete = false)
    {
        InitializeComponent();
        if (!string.IsNullOrWhiteSpace(prompt))
            PromptText.Text = prompt;
        else if (isDelete)
            PromptText.Text = "This is a recurring task. What should be deleted?";
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (ScopeThisAndFuture.IsChecked == true)
            SelectedScope = RecurrenceEditScope.ThisAndFuture;
        else if (ScopeEntire.IsChecked == true)
            SelectedScope = RecurrenceEditScope.EntireSeries;
        else
            SelectedScope = RecurrenceEditScope.ThisOccurrenceOnly;

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
