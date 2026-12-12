namespace TaskDash.UI.Commands;

public sealed class CommandPaletteService
{
    private readonly List<AppCommand> _commands = new();

    public void Register(AppCommand command)
    {
        _commands.RemoveAll(c => c.Id == command.Id);
        _commands.Add(command);
    }

    public IReadOnlyList<AppCommand> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return _commands.OrderBy(c => c.Title).ToList();

        var q = query.Trim().ToLowerInvariant();
        return _commands
            .Where(c =>
                c.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (c.Subtitle?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || c.Keywords.Any(k => k.Contains(q, StringComparison.OrdinalIgnoreCase))
                || c.Id.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Title)
            .ToList();
    }
}
