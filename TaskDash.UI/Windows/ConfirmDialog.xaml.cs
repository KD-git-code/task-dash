using System.Windows;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.UI.Motion;

namespace TaskDash.UI.Windows;

public partial class ConfirmDialog : Window
{
    private readonly string? _requiredPhrase;

    public ConfirmDialog(
        string title,
        string message,
        string? detail = null,
        string confirmLabel = "Confirm",
        string cancelLabel = "Cancel",
        bool isDestructive = false,
        string? requiredPhrase = null)
    {
        InitializeComponent();
        _requiredPhrase = string.IsNullOrWhiteSpace(requiredPhrase) ? null : requiredPhrase.Trim();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;

        if (!string.IsNullOrWhiteSpace(detail))
        {
            DetailText.Text = detail;
            DetailText.Visibility = Visibility.Visible;
        }

        ConfirmBtn.Content = confirmLabel;
        CancelBtn.Content = cancelLabel;
        if (string.IsNullOrEmpty(cancelLabel))
            CancelBtn.Visibility = Visibility.Collapsed;

        if (isDestructive)
        {
            ConfirmBtn.Style = (Style)FindResource("BtnDanger");
            TitleDot.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "Theme.Danger");
        }

        if (_requiredPhrase != null)
        {
            TypeConfirmPanel.Visibility = Visibility.Visible;
            TypeConfirmLabel.Text = $"Type \"{_requiredPhrase}\" to confirm:";
            ConfirmBtn.IsEnabled = false;
        }

        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var motion = App.Services.GetService<IMotionService>();
            if (motion is { EffectiveEnabled: true })
            {
                RootFrame.Opacity = 0;
                await Task.WhenAll(
                    motion.DialogOpacityAsync(RootFrame, 0, 1, 130),
                    motion.DialogScaleAsync(RootFrame, 0.96, 1.0, 130));
            }
        }
        catch { RootFrame.Opacity = 1; }
    }

    private void TypeConfirmBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_requiredPhrase == null) return;
        ConfirmBtn.IsEnabled = string.Equals(
            TypeConfirmBox.Text?.Trim(),
            _requiredPhrase,
            StringComparison.Ordinal);
    }

    public static bool Ask(
        Window? owner,
        string title,
        string message,
        string? detail = null,
        string confirmLabel = "Confirm",
        bool isDestructive = false,
        string? requiredPhrase = null,
        string cancelLabel = "Cancel")
    {
        var dlg = new ConfirmDialog(title, message, detail, confirmLabel, cancelLabel, isDestructive, requiredPhrase);
        if (owner != null && owner != dlg)
            dlg.Owner = owner;
        return dlg.ShowDialog() == true;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Cancel_Click(sender, e);
        }
    }
}
