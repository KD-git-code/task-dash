namespace TaskDash.Application.Interfaces;

public interface INotificationService
{
    /// <summary>Scan for due reminders and show toasts. Safe to call repeatedly.</summary>
    Task CheckAndNotifyAsync();

    void ShowToast(string title, string body);

    Task SnoozeReminderAsync(Guid reminderId, TimeSpan duration);
}
