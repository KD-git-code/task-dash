using System.Windows;
using System.Windows.Media;
using TaskDash.Domain.Entities;

namespace TaskDash.UI.Models;

public sealed class TaskRowVm
{
    public Guid InstanceId { get; init; }
    public Guid TaskId { get; init; }
    public string Title { get; init; } = "";
    public string? Notes { get; init; }
    public string CategoryName { get; init; } = "";
    public string PriorityLabel { get; init; } = "";
    public Priority Priority { get; init; }
    public DateTime ScheduledDate { get; init; }
    public DateTime? Deadline { get; init; }
    public string DateLabel { get; init; } = "";
    public CompletionStatus Status { get; init; }
    public string StatusLabel { get; init; } = "";
    public bool IsCompleted { get; init; }
    public bool IsOverdue { get; init; }
    public bool CanReopen { get; init; }
    public bool CanClose { get; init; }
    public bool ShowCheckbox { get; init; } = true;
    public TextDecorationCollection? Strike => IsCompleted ? TextDecorations.Strikethrough : null;
    public Brush StatusBrush { get; init; } = Brushes.Transparent;
    public Brush PriorityBrush { get; init; } = Brushes.Transparent;

    public static TaskRowVm FromInstance(TaskInstance i, bool showCheckbox = true)
    {
        var completed = i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate;
        var overdue = i.Status == CompletionStatus.Overdue
                      || (!completed && i.Status != CompletionStatus.Skipped
                          && i.ScheduledDate.Date < DateTime.Today);
        var dueToday = !completed && i.ScheduledDate.Date == DateTime.Today;
        var priority = i.Task?.Priority ?? Priority.Normal;
        return new TaskRowVm
        {
            InstanceId = i.Id,
            TaskId = i.TaskId,
            Title = i.Task?.Title ?? "(task)",
            Notes = i.Task?.Notes,
            CategoryName = i.Task?.Category?.Name ?? "",
            Priority = priority,
            PriorityLabel = priority.ToString(),
            PriorityBrush = PriorityToBrush(priority),
            StatusBrush = StatusToBrush(completed, overdue, dueToday),
            ScheduledDate = i.ScheduledDate.Date,
            Deadline = i.Task?.Deadline,
            DateLabel = FormatDate(i.ScheduledDate.Date),
            Status = i.Status,
            StatusLabel = StatusText(i.Status),
            IsCompleted = completed,
            IsOverdue = overdue,
            CanReopen = completed || i.Status == CompletionStatus.Skipped,
            CanClose = !completed && i.Status != CompletionStatus.Skipped
                       && (overdue || dueToday || i.ScheduledDate.Date <= DateTime.Today),
            ShowCheckbox = showCheckbox
        };
    }

    public static TaskRowVm FromTaskDefinition(TaskItem t, CompletionStatus? latestStatus = null, DateTime? relevantDate = null)
    {
        var completed = latestStatus is CompletionStatus.Completed or CompletionStatus.CompletedLate;
        var date = relevantDate?.Date ?? t.Deadline?.Date ?? t.StartDate?.Date ?? t.CreatedAt.Date;
        var overdue = !completed && (
            latestStatus == CompletionStatus.Overdue
            || (t.Deadline.HasValue && t.Deadline.Value.Date < DateTime.Today)
            || date < DateTime.Today);
        var dueToday = !completed && date == DateTime.Today;
        return new TaskRowVm
        {
            InstanceId = Guid.Empty,
            TaskId = t.Id,
            Title = t.Title,
            Notes = t.Notes,
            CategoryName = t.Category?.Name ?? "",
            Priority = t.Priority,
            PriorityLabel = t.Priority.ToString(),
            PriorityBrush = PriorityToBrush(t.Priority),
            StatusBrush = StatusToBrush(completed, overdue, dueToday),
            ScheduledDate = date,
            Deadline = t.Deadline,
            DateLabel = FormatDate(date),
            Status = latestStatus ?? CompletionStatus.Pending,
            StatusLabel = completed ? "Done" : overdue ? "Overdue" : dueToday ? "Due today" : StatusText(latestStatus ?? CompletionStatus.Pending),
            IsCompleted = completed,
            IsOverdue = overdue,
            CanReopen = completed,
            CanClose = !completed && (overdue || dueToday || (t.Deadline?.Date <= DateTime.Today)),
            ShowCheckbox = false
        };
    }

    private static string FormatDate(DateTime d)
    {
        var today = DateTime.Today;
        if (d == today) return "Today";
        if (d == today.AddDays(1)) return "Tomorrow";
        if (d == today.AddDays(-1)) return "Yesterday";
        if (d.Year == today.Year) return d.ToString("ddd d MMM");
        return d.ToString("d MMM yyyy");
    }

    private static string StatusText(CompletionStatus s) => s switch
    {
        CompletionStatus.Completed => "Done",
        CompletionStatus.CompletedLate => "Done late",
        CompletionStatus.Overdue => "Overdue",
        CompletionStatus.Skipped => "Skipped",
        _ => "Open"
    };

    private static Brush StatusToBrush(bool completed, bool overdue, bool dueToday)
    {
        try
        {
            var res = System.Windows.Application.Current?.Resources;
            if (res != null)
            {
                if (completed && res["Theme.Success"] is SolidColorBrush ok) return ok;
                if (overdue && res["Theme.Danger"] is SolidColorBrush bad) return bad;
                if (dueToday && res["Theme.Warning"] is SolidColorBrush warn) return warn;
                if (res["Theme.Secondary"] is SolidColorBrush sec) return sec;
            }
        }
        catch { }

        if (completed) return new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
        if (overdue) return new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
        if (dueToday) return new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
        return new SolidColorBrush(Color.FromRgb(0x63, 0x66, 0xF1));
    }

    private static Brush PriorityToBrush(Priority p) => p switch
    {
        Priority.Critical => new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),
        Priority.High => new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
        Priority.Normal => new SolidColorBrush(Color.FromRgb(0x63, 0x66, 0xF1)),
        Priority.Low => new SolidColorBrush(Color.FromRgb(0x8B, 0x8B, 0x96)),
        _ => new SolidColorBrush(Color.FromRgb(0x8B, 0x8B, 0x96))
    };
}
