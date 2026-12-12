namespace TaskDash.UI.Commands;

public sealed class AppCommand
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    public required Func<Task> Execute { get; init; }
    public string[] Keywords { get; init; } = Array.Empty<string>();
}
