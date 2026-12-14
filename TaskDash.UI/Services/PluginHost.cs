using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Models;
using TaskDash.Core.Plugins;
using TaskDash.Domain.Entities;
using TaskDash.UI.Commands;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Services;

public sealed class DiscoveredPluginInfo
{
    public required PluginManifest Manifest { get; init; }
    public required string FolderPath { get; init; }
    public bool IsEnabled { get; set; }
    public bool IsLoaded { get; set; }
    public string Status { get; set; } = "Disabled";
}

/// <summary>
/// Safe isolated plugin host. Discovers manifests in %LOCALAPPDATA%\TaskDash\Plugins\<id>\plugin.json,
/// validates MinApiVersion, loads enabled plugins in collectible AssemblyLoadContexts, and isolates failures.
/// Plugins are disabled by default until explicitly enabled by the user.
/// </summary>
public sealed class PluginHost : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly ILogger<PluginHost> _log;
    private readonly List<DiscoveredPluginInfo> _discovered = new();
    private readonly List<(ITaskDashPlugin Plugin, AssemblyLoadContext Alc)> _loaded = new();

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string PluginsRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TaskDash", "Plugins");

    private static string StatePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TaskDash", "plugins-state.json");

    public IReadOnlyList<DiscoveredPluginInfo> Discovered => _discovered;

    public PluginHost(IServiceProvider services, ILogger<PluginHost> log)
    {
        _services = services;
        _log = log;
    }

    public async Task DiscoverAndLoadEnabledAsync()
    {
        Directory.CreateDirectory(PluginsRoot);
        _discovered.Clear();

        var enabledIds = LoadEnabledIds();

        foreach (var dir in Directory.GetDirectories(PluginsRoot))
        {
            var manifestPath = Path.Combine(dir, "plugin.json");
            if (!File.Exists(manifestPath)) continue;

            try
            {
                var json = await File.ReadAllTextAsync(manifestPath);
                var manifest = JsonSerializer.Deserialize<PluginManifest>(json, JsonOpts);
                if (manifest == null || string.IsNullOrWhiteSpace(manifest.Id))
                    continue;

                var info = new DiscoveredPluginInfo
                {
                    Manifest = manifest,
                    FolderPath = dir,
                    IsEnabled = enabledIds.Contains(manifest.Id)
                };

                if (!manifest.IsApiCompatible())
                {
                    info.Status = $"Incompatible (requires API {manifest.MinApiVersion}, host is {PluginApiVersion.Current})";
                    info.IsEnabled = false;
                }
                else if (info.IsEnabled)
                {
                    await TryLoadPluginAsync(info);
                }
                else
                {
                    info.Status = "Disabled (opt-in)";
                }

                _discovered.Add(info);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Skipping invalid plugin manifest in {Dir}", dir);
            }
        }
    }

    private async Task TryLoadPluginAsync(DiscoveredPluginInfo info)
    {
        try
        {
            var dllPath = Path.Combine(info.FolderPath, info.Manifest.EntryAssembly);
            if (!File.Exists(dllPath))
            {
                info.Status = $"Missing assembly: {info.Manifest.EntryAssembly}";
                return;
            }

            var alc = new PluginLoadContext(dllPath);
            var asm = alc.LoadFromAssemblyPath(dllPath);
            var pluginType = asm.GetTypes()
                .FirstOrDefault(t => typeof(ITaskDashPlugin).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface);

            if (pluginType == null)
            {
                alc.Unload();
                info.Status = "No ITaskDashPlugin implementation found";
                return;
            }

            if (Activator.CreateInstance(pluginType) is not ITaskDashPlugin instance)
            {
                alc.Unload();
                info.Status = "Failed to instantiate plugin";
                return;
            }

            var caps = info.Manifest.ParseCapabilities();
            var ctx = new PluginHostContext(info.Manifest.Id, caps, _services, _log);
            await instance.InitializeAsync(ctx);

            _loaded.Add((instance, alc));
            info.IsLoaded = true;
            info.Status = "Loaded";
            _log.LogInformation("Loaded plugin {PluginId} v{Version}", info.Manifest.Id, info.Manifest.Version);
        }
        catch (Exception ex)
        {
            info.Status = $"Load error: {ex.Message}";
            _log.LogError(ex, "Failed to load plugin {PluginId}", info.Manifest.Id);
        }
    }

    public void SetPluginEnabled(string pluginId, bool enabled)
    {
        var ids = LoadEnabledIds();
        if (enabled) ids.Add(pluginId);
        else ids.Remove(pluginId);

        var tmp = StatePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(ids.ToList(), JsonOpts));
        File.Move(tmp, StatePath, overwrite: true);
    }

    private static HashSet<string> LoadEnabledIds()
    {
        try
        {
            if (!File.Exists(StatePath)) return new(StringComparer.OrdinalIgnoreCase);
            var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(StatePath), JsonOpts);
            return new HashSet<string>(list ?? new(), StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    public void Dispose()
    {
        foreach (var (plugin, alc) in _loaded)
        {
            try { plugin.ShutdownAsync().GetAwaiter().GetResult(); } catch { }
            try { alc.Unload(); } catch { }
        }
        _loaded.Clear();
    }

    private sealed class PluginLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver _resolver;

        public PluginLoadContext(string pluginPath) : base(isCollectible: true)
        {
            _resolver = new AssemblyDependencyResolver(pluginPath);
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            // Share TaskDash.Core contracts with the host so ITaskDashPlugin types match
            if (string.Equals(assemblyName.Name, "TaskDash.Core", StringComparison.OrdinalIgnoreCase))
                return null;
            var path = _resolver.ResolveAssemblyToPath(assemblyName);
            return path != null ? LoadFromAssemblyPath(path) : null;
        }
    }

    private sealed class PluginHostContext : IPluginHostContext
    {
        private readonly IServiceProvider _services;
        private readonly ILogger _log;

        public string PluginId { get; }
        public PluginCapability GrantedCapabilities { get; }

        public PluginHostContext(string pluginId, PluginCapability caps, IServiceProvider services, ILogger log)
        {
            PluginId = pluginId;
            GrantedCapabilities = caps;
            _services = services;
            _log = log;
        }

        public async Task<IReadOnlyList<PluginTaskSnapshot>> GetActiveTasksAsync()
        {
            if (!GrantedCapabilities.HasFlag(PluginCapability.ReadTasks))
                throw new UnauthorizedAccessException($"Plugin '{PluginId}' does not have ReadTasks capability.");

            using var scope = _services.CreateScope();
            var tasks = scope.ServiceProvider.GetRequiredService<ITaskService>();
            var list = await tasks.GetActiveTasksAsync();
            return list.Select(t => new PluginTaskSnapshot
            {
                Id = t.Id,
                Title = t.Title,
                Priority = t.Priority.ToString(),
                CategoryName = t.Category?.Name,
                Deadline = t.Deadline,
                IsArchived = t.IsArchived
            }).ToList();
        }

        public async Task<Guid?> CreateTaskAsync(PluginTaskCreateRequest request)
        {
            if (!GrantedCapabilities.HasFlag(PluginCapability.WriteTasks))
                throw new UnauthorizedAccessException($"Plugin '{PluginId}' does not have WriteTasks capability.");

            using var scope = _services.CreateScope();
            var tasks = scope.ServiceProvider.GetRequiredService<ITaskService>();
            var priority = Enum.TryParse<Priority>(request.Priority, true, out var p) ? p : Priority.Normal;
            var res = await tasks.CreateFromWriteAsync(new TaskWriteRequest
            {
                Title = request.Title,
                Notes = request.Notes,
                Deadline = request.Deadline,
                Priority = priority,
                EstimatedMinutes = request.EstimatedMinutes,
                Type = TaskType.OneTime
            });
            if (res.Succeeded)
            {
                AppEvents.RaiseDataChanged();
                return res.Value?.Id;
            }
            return null;
        }

        public void RegisterCommand(string id, string title, string subtitle, Func<Task> execute)
        {
            if (!GrantedCapabilities.HasFlag(PluginCapability.CommandPalette))
                throw new UnauthorizedAccessException($"Plugin '{PluginId}' does not have CommandPalette capability.");

            var palette = _services.GetService<CommandPaletteService>();
            palette?.Register(new AppCommand
            {
                Id = $"plugin.{PluginId}.{id}",
                Title = title,
                Subtitle = subtitle,
                Keywords = new[] { "plugin", PluginId },
                Execute = execute
            });
        }

        public void ShowToast(string message)
        {
            if (!GrantedCapabilities.HasFlag(PluginCapability.Notifications)) return;
            _services.GetService<IToastService>()?.Info(message);
        }

        public void LogInfo(string message) =>
            _log.LogInformation("[Plugin:{PluginId}] {Message}", PluginId, message);
    }
}
