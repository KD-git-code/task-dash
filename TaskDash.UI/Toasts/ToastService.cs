namespace TaskDash.UI.Toasts;

public sealed class ToastService : IToastService
{
    public event Action<ToastRequest>? Published;

    public void Show(ToastRequest request) => Published?.Invoke(request);

    public void Info(string message, int durationMs = 4500)
        => Show(new ToastRequest { Message = message, Kind = ToastKind.Info, DurationMs = durationMs });

    public void Success(string message, int durationMs = 4500)
        => Show(new ToastRequest { Message = message, Kind = ToastKind.Success, DurationMs = durationMs });

    public void Warning(string message, int durationMs = 5000)
        => Show(new ToastRequest { Message = message, Kind = ToastKind.Warning, DurationMs = durationMs });

    public void ShowWithUndo(string message, Func<Task> undoAction, int durationMs = 7000)
        => Show(new ToastRequest
        {
            Message = message,
            Kind = ToastKind.Info,
            DurationMs = durationMs,
            ActionLabel = "Undo",
            Action = undoAction
        });
}
