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
    public bool ShowDeadlineTime { get; init; }
    public string DeadlineTimeLabel => !Deadline.HasValue ? "" :
        Deadline.Value.Date == ScheduledDate.Date
            ? $"Due {Deadline.Value:HH:mm}"
            : $"Due {Deadline.Value:d MMM · HH:mm}";
    public Visibility DeadlineTimeVisibility => (ShowDeadlineTime && Deadline.HasValue)
        ? Visibility.Visible : Visibility.Collapsed;
    public bool HasCategory => !string.IsNullOrWhiteSpace(CategoryName);
    public Visibility CategoryVisibility => HasCategory ? Visibility.Visible : Visibility.Collapsed;
    public int? EstimatedMinutes { get; init; }
    public int? ActualMinutes { get; init; }
    public string EstimatedLabel => (EstimatedMinutes, ActualMinutes) switch
    {
        (> 0, > 0) => $"{ActualMinutes}/{EstimatedMinutes}m",
        (> 0, _) => $"{EstimatedMinutes}m",
        (_, > 0) => $"{ActualMinutes}m logged",
        _ => ""
    };
    public Visibility EstimatedVisibility => (EstimatedMinutes is > 0 || ActualMinutes is > 0)
        ? Visibility.Visible : Visibility.Collapsed;
    public Visibility PriorityBadgeVisibility => Priority is Priority.High or Priority.Critical
        ? Visibility.Visible : Visibility.Collapsed;
    public int SubtaskTotal { get; init; }
    public int SubtaskDone { get; init; }
    public string SubtaskLabel => SubtaskTotal > 0 ? $"☑ {SubtaskDone}/{SubtaskTotal}" : "";
    public Visibility SubtaskVisibility => SubtaskTotal > 0 ? Visibility.Visible : Visibility.Collapsed;
    public string AgingLabel { get; init; } = "";
    public Visibility AgingVisibility => string.IsNullOrEmpty(AgingLabel) ? Visibility.Collapsed : Visibility.Visible;
    public TextDecorationCollection? Strike => IsCompleted ? TextDecorations.Strikethrough : null;
    public Brush StatusBrush { get; init; } = Brushes.Transparent;
    public Brush PriorityBrush { get; init; } = Brushes.Transparent;

    public static TaskRowVm FromInstance(TaskInstance i, bool showCheckbox = true, bool showDeadlineTime = false)
    {
        var completed = i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate;
        var overdue = i.Status == CompletionStatus.Overdue
                      || (!completed && i.Status != CompletionStatus.Skipped
                          && i.ScheduledDate.Date < DateTime.Today);
        var dueToday = !completed && i.ScheduledDate.Date == DateTime.Today;
        var priority = i.Task?.Priority ?? Priority.Normal;
        var subtasks = i.Task?.Subtasks;
        var subTotal = subtasks?.Count ?? 0;
        var subDone = subtasks?.Count(s => s.IsCompleted) ?? 0;
        var agingLabel = FormatAging(completed, i.Task?.DeferredCount ?? 0, overdue ? (DateTime.Today - i.ScheduledDate.Date).Days : 0);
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
            EstimatedMinutes = i.Task?.EstimatedMinutes,
            ActualMinutes = i.ActualMinutes,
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
            ShowCheckbox = showCheckbox,
            ShowDeadlineTime = showDeadlineTime,
            SubtaskTotal = subTotal,
            SubtaskDone = subDone,
            AgingLabel = agingLabel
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
        var subTotal = t.Subtasks?.Count ?? 0;
        var subDone = t.Subtasks?.Count(s => s.IsCompleted) ?? 0;
        var agingLabel = FormatAging(completed || t.IsArchived, t.DeferredCount, overdue ? (DateTime.Today - date).Days : 0);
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
            EstimatedMinutes = t.EstimatedMinutes,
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
            ShowCheckbox = false,
            SubtaskTotal = subTotal,
            SubtaskDone = subDone,
            AgingLabel = agingLabel
        };
    }

    public static string FormatAging(bool doneOrArchived, int deferredCount, int overdueDays)
    {
        if (doneOrArchived) return "";
        if (deferredCount >= 3) return $"Deferred {deferredCount}×";
        if (overdueDays >= 7) return $"Aging · {overdueDays}d";
        return "";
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

    private static readonly SolidColorBrush FallbackSuccessBrush = FrozenRgb(0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush FallbackDangerBrush = FrozenRgb(0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush FallbackWarningBrush = FrozenRgb(0xF5, 0x9E, 0x0B);
    private static readonly SolidColorBrush FallbackSecondaryBrush = FrozenRgb(0x63, 0x66, 0xF1);
    private static readonly SolidColorBrush FallbackLowBrush = FrozenRgb(0x8B, 0x8B, 0x96);

    private static SolidColorBrush FrozenRgb(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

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

        if (completed) return FallbackSuccessBrush;
        if (overdue) return FallbackDangerBrush;
        if (dueToday) return FallbackWarningBrush;
        return FallbackSecondaryBrush;
    }

    private static Brush PriorityToBrush(Priority p) => p switch
    {
        Priority.Critical => FallbackDangerBrush,
        Priority.High => FallbackWarningBrush,
        Priority.Normal => FallbackSecondaryBrush,
        Priority.Low => FallbackLowBrush,
        _ => FallbackLowBrush
    };
}
