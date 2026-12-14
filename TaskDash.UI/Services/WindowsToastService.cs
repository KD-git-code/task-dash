using Microsoft.Extensions.DependencyInjection;
using Microsoft.Toolkit.Uwp.Notifications;
using TaskDash.Application.Interfaces;

namespace TaskDash.UI.Services;

/// <summary>
/// Native Windows toast notifications with Complete / Snooze / Open actions.
/// Requires package: Microsoft.Toolkit.Uwp.Notifications
/// </summary>
public static class WindowsToastService
{
    public const string ActionComplete = "complete";
    public const string ActionSnooze = "snooze";
    public const string ActionOpen = "open";

    private static bool _activatedHooked;

    public static void EnsureActivationHandler()
    {
        if (_activatedHooked) return;
        _activatedHooked = true;

        try
        {
            // Lambda avoids hard-coding the event-args type name across package versions.
            ToastNotificationManagerCompat.OnActivated += toastArgs =>
            {
                try
                {
                    var args = ToastArguments.Parse(toastArgs.Argument);
                    var action = args.TryGetValue("action", out var a) ? a : ActionOpen;

                    Guid.TryParse(args.TryGetValue("reminderId", out var rid) ? rid : null, out var reminderId);
                    Guid.TryParse(args.TryGetValue("taskId", out var tid) ? tid : null, out var taskId);
                    Guid.TryParse(args.TryGetValue("instanceId", out var iid) ? iid : null, out var instanceId);
                    int.TryParse(args.TryGetValue("snoozeMinutes", out var sm) ? sm : "10", out var snoozeMinutes);

                    System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () =>
                    {
                        await HandleActionAsync(action, reminderId, taskId, instanceId, snoozeMinutes);
                    });
                }
                catch
                {
                    // ignore activation errors
                }
            };
        }
        catch
        {
            // Package / OS toast support unavailable — activation will not be hooked.
        }
    }

    public static void ShowFocusCompleteToast(string taskTitle, int loggedMinutes)
    {
        EnsureActivationHandler();

        try
        {
            var body = loggedMinutes > 0
                ? $"Session finished for \"{taskTitle}\" ({loggedMinutes}m logged)."
                : $"Session finished for \"{taskTitle}\".";

            var builder = new ToastContentBuilder()
                .AddText("TaskDash — Focus Complete")
                .AddText(body)
                .AddArgument("action", ActionOpen)
                .AddButton(new ToastButton()
                    .SetContent("Open")
                    .AddArgument("action", ActionOpen));

            builder.Show();
        }
        catch
        {
            // Fallback or ignore if toasts are disabled/unavailable
        }
    }

    public static void ShowReminderToast(
        Guid reminderId,
        Guid taskId,
        Guid? instanceId,
        string taskTitle,
        string message)
    {
        EnsureActivationHandler();

        var instanceIdStr = (instanceId ?? Guid.Empty).ToString();

        try
        {
            var builder = new ToastContentBuilder()
                .AddText("TaskDash")
                .AddText(taskTitle)
                .AddText(message)
                .AddArgument("action", ActionOpen)
                .AddArgument("reminderId", reminderId.ToString())
                .AddArgument("taskId", taskId.ToString())
                .AddArgument("instanceId", instanceIdStr)
                .AddButton(new ToastButton()
                    .SetContent("Complete")
                    .AddArgument("action", ActionComplete)
                    .AddArgument("reminderId", reminderId.ToString())
                    .AddArgument("taskId", taskId.ToString())
                    .AddArgument("instanceId", instanceIdStr))
                .AddButton(new ToastButton()
                    .SetContent("Snooze 10m")
                    .AddArgument("action", ActionSnooze)
                    .AddArgument("snoozeMinutes", "10")
                    .AddArgument("reminderId", reminderId.ToString())
                    .AddArgument("taskId", taskId.ToString())
                    .AddArgument("instanceId", instanceIdStr))
                .AddButton(new ToastButton()
                    .SetContent("Open")
                    .AddArgument("action", ActionOpen)
                    .AddArgument("reminderId", reminderId.ToString())
                    .AddArgument("taskId", taskId.ToString())
                    .AddArgument("instanceId", instanceIdStr));

            // Show() is an extension method from Microsoft.Toolkit.Uwp.Notifications
            builder.Show();
        }
        catch
        {
            // Fallback: in-app floating window if native toast fails
            App.ShowToast(taskTitle, message);
        }
    }

    private static async Task HandleActionAsync(
        string action,
        Guid reminderId,
        Guid taskId,
        Guid instanceId,
        int snoozeMinutes)
    {
        try
        {
            using var scope = App.Services.CreateScope();
            var taskService = scope.ServiceProvider.GetRequiredService<ITaskService>();
            var monitor = scope.ServiceProvider.GetRequiredService<IReminderMonitor>();

            switch (action)
            {
                case ActionComplete:
                    if (instanceId != Guid.Empty)
                    {
                        await taskService.CompleteInstanceAsync(instanceId);
                        AppEvents.RaiseDataChanged();
                    }
                    if (reminderId != Guid.Empty)
                        await monitor.MarkTriggeredAsync(reminderId);
                    break;

                case ActionSnooze:
                    if (reminderId != Guid.Empty)
                        await monitor.SnoozeAsync(reminderId, TimeSpan.FromMinutes(Math.Max(1, snoozeMinutes)));
                    break;

                case ActionOpen:
                default:
                    if (System.Windows.Application.Current?.MainWindow is MainWindow mw)
                    {
                        mw.Show();
                        mw.WindowState = System.Windows.WindowState.Normal;
                        mw.Activate();
                    }
                    break;
            }
        }
        catch
        {
            // swallow – toast actions must not crash the app
        }
    }
}
