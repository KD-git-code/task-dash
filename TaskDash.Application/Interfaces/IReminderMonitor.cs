namespace TaskDash.Application.Interfaces;

public class DueReminder
{
    public Guid ReminderId { get; set; }
    public Guid TaskId { get; set; }
    public Guid? InstanceId { get; set; }
    public string TaskTitle { get; set; } = "";
    public DateTime DueAt { get; set; }
    public string Message { get; set; } = "";
}

public interface IReminderMonitor
{
    Task<IReadOnlyList<DueReminder>> GetDueRemindersAsync();
    Task MarkTriggeredAsync(Guid reminderId);
    Task SnoozeAsync(Guid reminderId, TimeSpan duration);
}
