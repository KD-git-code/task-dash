using System.IO;
using System.Text.Json;
using TaskDash.Domain.Themes;

namespace TaskDash.UI.Themes;

/// <summary>
/// Runtime theme pool: built-in catalog + user custom sets in
/// %LOCALAPPDATA%\TaskDash\custom-themes.json
/// </summary>
public static class ThemeRegistry
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private static List<ThemeInfo> _custom = new();
    private static bool _loaded;

    public static string CustomThemesPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash", "custom-themes.json");

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        ReloadFromDisk();
    }

    /// <summary>Re-read custom-themes.json (e.g. after external edit).</summary>
    public static void ReloadFromDisk()
    {
        _loaded = true;
        _custom = new List<ThemeInfo>();
        try
        {
            var path = CustomThemesPath;
            if (!File.Exists(path)) return;
            var json = File.ReadAllText(path);
            var list = JsonSerializer.Deserialize<List<ThemeDto>>(json, JsonOpts);
            if (list == null) return;
            _custom = list
                .Where(d => !string.IsNullOrWhiteSpace(d.Id)
                            && ThemeCatalog.IsValidHex(d.BaseHex)
                            && ThemeCatalog.IsValidHex(d.SecondaryHex)
                            && ThemeCatalog.IsValidHex(d.AccentHex))
                .Select(d => new ThemeInfo
                {
                    Id = d.Id!.Trim().ToLowerInvariant(),
                    DisplayName = string.IsNullOrWhiteSpace(d.DisplayName) ? d.Id! : d.DisplayName!,
                    Description = d.Description ?? "Custom theme",
                    BaseHex = d.BaseHex!,
                    SecondaryHex = d.SecondaryHex!,
                    AccentHex = d.AccentHex!,
                    IsLight = d.IsLight,
                    IsBuiltIn = false,
                    OnSecondaryTextHex = d.OnSecondaryTextHex,
                    OnAccentTextHex = d.OnAccentTextHex
                })
                .Where(t => ThemeCatalog.Get(t.Id) == null) // don't override built-ins
                .ToList();
        }
        catch
        {
            _custom = new List<ThemeInfo>();
        }
    }

    public static IReadOnlyList<ThemeInfo> All
    {
        get
        {
            EnsureLoaded();
            return ThemeCatalog.BuiltIn.Concat(_custom).ToList();
        }
    }

    public static ThemeInfo? Get(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        EnsureLoaded();
        return All.FirstOrDefault(t =>
            string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public static bool AddOrUpdateCustom(ThemeInfo theme)
    {
        if (theme.IsBuiltIn) return false;
        if (ThemeCatalog.Get(theme.Id) != null) return false;
        if (!ThemeCatalog.IsValidHex(theme.BaseHex)
            || !ThemeCatalog.IsValidHex(theme.SecondaryHex)
            || !ThemeCatalog.IsValidHex(theme.AccentHex))
            return false;

        EnsureLoaded();
        _custom.RemoveAll(t => string.Equals(t.Id, theme.Id, StringComparison.OrdinalIgnoreCase));
        _custom.Add(new ThemeInfo
        {
            Id = theme.Id.Trim().ToLowerInvariant(),
            DisplayName = theme.DisplayName,
            Description = theme.Description,
            BaseHex = theme.BaseHex,
            SecondaryHex = theme.SecondaryHex,
            AccentHex = theme.AccentHex,
            IsLight = theme.IsLight,
            IsBuiltIn = false,
            OnSecondaryTextHex = theme.OnSecondaryTextHex,
            OnAccentTextHex = theme.OnAccentTextHex
        });
        return SaveCustom();
    }

    public static bool RemoveCustom(string id)
    {
        EnsureLoaded();
        var n = _custom.RemoveAll(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
        if (n == 0) return false;
        return SaveCustom();
    }

    private static bool SaveCustom()
    {
        try
        {
            var dir = Path.GetDirectoryName(CustomThemesPath)!;
            Directory.CreateDirectory(dir);
            var dtos = _custom.Select(t => new ThemeDto
            {
                Id = t.Id,
                DisplayName = t.DisplayName,
                Description = t.Description,
                BaseHex = t.BaseHex,
                SecondaryHex = t.SecondaryHex,
                AccentHex = t.AccentHex,
                IsLight = t.IsLight,
                OnSecondaryTextHex = t.OnSecondaryTextHex,
                OnAccentTextHex = t.OnAccentTextHex
            }).ToList();
            File.WriteAllText(CustomThemesPath, JsonSerializer.Serialize(dtos, JsonOpts));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private sealed class ThemeDto
    {
        public string? Id { get; set; }
        public string? DisplayName { get; set; }
        public string? Description { get; set; }
        public string? BaseHex { get; set; }
        public string? SecondaryHex { get; set; }
        public string? AccentHex { get; set; }
        public bool IsLight { get; set; }
        public string? OnSecondaryTextHex { get; set; }
        public string? OnAccentTextHex { get; set; }
    }
}
