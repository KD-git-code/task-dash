using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Controls;
using TaskDash.UI.Toasts;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Services;

/// <summary>
/// Shared action wiring for TaskRowControl across Today, Planning, and Calendar views.
/// Ensures consistent Undo toasts, themed confirmations, and single DataChanged notifications.
/// </summary>
public static class TaskRowActions
{
    public static void Wire(TaskRowControl row, FrameworkElement host, ITaskService tasks)
    {
        row.CompleteRequested += async vm =>
        {
            // Give the row's completion animation a brief beat before list refresh
            var motion = App.Services.GetService<Motion.IMotionService>();
            if (motion is { EffectiveEnabled: true })
                await Task.Delay(240);

            await tasks.CompleteInstanceAsync(vm.InstanceId);
            AppEvents.RaiseDataChanged();
            TryShowUndo("Task completed", async () =>
            {
                await tasks.UncompleteInstanceAsync(vm.InstanceId);
                AppEvents.RaiseDataChanged();
            });
        };

        row.FocusRequested += vm =>
        {
            var focus = App.Services.GetService<FocusTimerService>();
            focus?.Start(vm.TaskId, vm.InstanceId, vm.Title, vm.EstimatedMinutes);
        };

        row.InspectRequested += vm =>
        {
            if (System.Windows.Application.Current?.MainWindow is MainWindow mw)
                mw.OpenInspector(vm.TaskId, vm.InstanceId);
        };

        row.UncompleteRequested += async vm =>
        {
            await tasks.UncompleteInstanceAsync(vm.InstanceId);
            AppEvents.RaiseDataChanged();
        };

        row.CloseRequested += async vm =>
        {
            await tasks.CompleteInstanceAsync(vm.InstanceId);
            AppEvents.RaiseDataChanged();
        };

        row.ReopenRequested += async vm =>
        {
            await tasks.UncompleteInstanceAsync(vm.InstanceId);
            AppEvents.RaiseDataChanged();
        };

        row.EditRequested += async vm =>
        {
            var task = await tasks.GetTaskByIdAsync(vm.TaskId);
            if (task == null) return;
            var win = new AddTaskWindow(task, vm.InstanceId) { Owner = Window.GetWindow(host) };
            win.ShowDialog();
        };

        row.ArchiveRequested += async vm =>
        {
            if (!ConfirmDialog.Ask(
                    Window.GetWindow(host),
                    "Archive task",
                    $"Archive \"{vm.Title}\"?",
                    "Historical completions are kept. You can restore it anytime from Archived.",
                    confirmLabel: "Archive"))
                return;

            await tasks.ArchiveTaskAsync(vm.TaskId);
            AppEvents.RaiseDataChanged();
            TryShowUndo("Task archived", async () =>
            {
                await tasks.RestoreTaskAsync(vm.TaskId);
                AppEvents.RaiseDataChanged();
            });
        };

        row.DeleteRequested += async vm =>
        {
            if (!ConfirmDialog.Ask(
                    Window.GetWindow(host),
                    "Delete task",
                    $"Permanently delete \"{vm.Title}\"?",
                    "This removes the task and its completion history and cannot be undone.",
                    confirmLabel: "Delete",
                    isDestructive: true))
                return;

            await tasks.DeleteTaskAsync(vm.TaskId);
            AppEvents.RaiseDataChanged();
            App.Services.GetService<IToastService>()?.Info("Task deleted.");
        };
    }

    private static void TryShowUndo(string message, Func<Task> undo)
    {
        try
        {
            App.Services.GetService<IToastService>()?.ShowWithUndo(message, undo);
        }
        catch { }
    }
}
