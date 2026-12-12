namespace TaskDash.UI.Toasts;

public interface IToastService
{
    event Action<ToastRequest>? Published;
    void Show(ToastRequest request);
    void Info(string message, int durationMs = 4500);
    void Success(string message, int durationMs = 4500);
    void Warning(string message, int durationMs = 5000);
    void ShowWithUndo(string message, Func<Task> undoAction, int durationMs = 7000);
}
