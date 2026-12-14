namespace TaskDash.Core.Plugins;

/// <summary>
/// Versioned Plugin SDK contract for TaskDash.
/// Plugins interact ONLY through IPluginHostContext facades — never raw DbContext or DPAPI keys.
/// </summary>
public static class PluginApiVersion
{
    public const string Current = "1.0.0";
    public static readonly Version CurrentVersion = new(1, 0, 0);
}

[Flags]
public enum PluginCapability
{
    None = 0,
    ReadTasks = 1 << 0,
    WriteTasks = 1 << 1,
    CommandPalette = 1 << 2,
    Notifications = 1 << 3,
    Network = 1 << 4
}

public sealed class PluginManifest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string MinApiVersion { get; set; } = "1.0.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string EntryAssembly { get; set; } = "";
    public List<string> RequestedCapabilities { get; set; } = new();

    public PluginCapability ParseCapabilities()
    {
        var flags = PluginCapability.None;
        foreach (var cap in RequestedCapabilities)
        {
            if (Enum.TryParse<PluginCapability>(cap, ignoreCase: true, out var parsed))
                flags |= parsed;
        }
        return flags;
    }

    public bool IsApiCompatible()
    {
        if (!System.Version.TryParse(MinApiVersion, out var min))
            return false;
        return PluginApiVersion.CurrentVersion >= min;
    }
}

public sealed class PluginTaskSnapshot
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";
    public string Priority { get; init; } = "Normal";
    public string? CategoryName { get; init; }
    public DateTime? Deadline { get; init; }
    public bool IsArchived { get; init; }
}

public sealed class PluginTaskCreateRequest
{
    public string Title { get; init; } = "";
    public string? Notes { get; init; }
    public DateTime? Deadline { get; init; }
    public string Priority { get; init; } = "Normal";
    public int? EstimatedMinutes { get; init; }
}

/// <summary>
/// Safe, capability-checked host facade passed to plugins during initialization.
/// </summary>
public interface IPluginHostContext
{
    string PluginId { get; }
    PluginCapability GrantedCapabilities { get; }

    Task<IReadOnlyList<PluginTaskSnapshot>> GetActiveTasksAsync();
    Task<Guid?> CreateTaskAsync(PluginTaskCreateRequest request);
    void RegisterCommand(string id, string title, string subtitle, Func<Task> execute);
    void ShowToast(string message);
    void LogInfo(string message);
}

public interface ITaskDashPlugin
{
    Task InitializeAsync(IPluginHostContext context, CancellationToken ct = default);
    Task ShutdownAsync(CancellationToken ct = default);
}
