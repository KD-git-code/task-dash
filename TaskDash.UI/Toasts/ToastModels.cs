namespace TaskDash.UI.Toasts;

public enum ToastKind { Info, Success, Warning }

public sealed class ToastRequest
{
    public string Message { get; init; } = "";
    public ToastKind Kind { get; init; } = ToastKind.Info;
    public int DurationMs { get; init; } = 5000;
    public string? ActionLabel { get; init; }
    public Func<Task>? Action { get; init; }
}
