using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Common;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Security;
using TaskDash.UI.Services;
using TaskDash.UI.Themes;
using TaskDash.UI.Toasts;
using TaskDash.UI.Windows;

namespace TaskDash.UI.ViewModels;

public partial class ThemeOptionVm : ObservableObject
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required Color BaseColor { get; init; }
    public required Color SecondaryColor { get; init; }
    public required Color AccentColor { get; init; }
    public bool IsCustom { get; init; }
    public Visibility DeleteVisibility => IsCustom ? Visibility.Visible : Visibility.Collapsed;

    [ObservableProperty] private bool _isSelected;
}

public partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly IExportService _exportService;
    private readonly IBackupService _backupService;
    private readonly ITaskService _taskService;
    private readonly IIcsImportService _icsService;

    [ObservableProperty] private string _databasePath = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _notificationsEnabled = true;
    [ObservableProperty] private bool _quietHoursEnabled;
    [ObservableProperty] private string _quietStartText = "22:00";
    [ObservableProperty] private string _quietEndText = "07:00";
    [ObservableProperty] private bool _autoBackupEnabled = true;
    [ObservableProperty] private int _autoBackupRetainCount = 3;
    [ObservableProperty] private string _lastBackupText = "Never";
    [ObservableProperty] private string _backupFolderFull = "";
    [ObservableProperty] private string _backupFolderDisplay = "";
    [ObservableProperty] private bool _encryptDatabaseAtRest;
    [ObservableProperty] private bool _carryIncompleteDailyToToday;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _keepRunningInTrayOnClose = true;
    [ObservableProperty] private string _pluginsSummaryText = "";
    [ObservableProperty] private string _selectedThemeId = ThemeManager.DefaultThemeId;
    [ObservableProperty] private bool _calendarExpandRecurring;
    [ObservableProperty] private string _uiDensity = DensityManager.Comfortable;
    [ObservableProperty] private bool _useMicaBackdrop = true;
    [ObservableProperty] private bool _isCompactDensity;
    [ObservableProperty] private bool _animationsEnabled = true;
    [ObservableProperty] private double _pageTransitionMs = 160;
    [ObservableProperty] private string _uiScalePercentText = "100";
    [ObservableProperty] private string _toastPosition = "bottom-right";
    [ObservableProperty] private bool _pomodoroEnabled;
    [ObservableProperty] private int _pomodoroWorkMinutes = 25;
    [ObservableProperty] private int _pomodoroBreakMinutes = 5;

    public ObservableCollection<ThemeOptionVm> Themes { get; } = new();

    public SettingsViewModel()
    {
        _settingsService = App.Services.GetRequiredService<ISettingsService>();
        _exportService = App.Services.GetRequiredService<IExportService>();
        _backupService = App.Services.GetRequiredService<IBackupService>();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        _icsService = App.Services.GetRequiredService<IIcsImportService>();

        RebuildThemeList();

        _ = LoadAsync();
    }

    private void RebuildThemeList()
    {
        Themes.Clear();
        foreach (var info in ThemeRegistry.All)
        {
            Themes.Add(new ThemeOptionVm
            {
                Id = info.Id,
                DisplayName = info.DisplayName,
                Description = info.Description,
                BaseColor = (Color)System.Windows.Media.ColorConverter.ConvertFromString(info.BaseHex)!,
                SecondaryColor = (Color)System.Windows.Media.ColorConverter.ConvertFromString(info.SecondaryHex)!,
                AccentColor = (Color)System.Windows.Media.ColorConverter.ConvertFromString(info.AccentHex)!,
                IsCustom = !info.IsBuiltIn,
                IsSelected = info.Id == ThemeManager.CurrentId
            });
        }
    }

    [RelayCommand]
    private void OpenThemeBuilder()
    {
        var win = new ThemeBuilderWindow
        {
            Owner = System.Windows.Application.Current?.MainWindow
        };
        if (win.ShowDialog() == true && !string.IsNullOrWhiteSpace(win.SavedThemeId))
        {
            ThemeManager.ReloadRegistry();
            RebuildThemeList();
            SelectTheme(win.SavedThemeId);
        }
    }

    public void DeleteCustomTheme(string themeId)
    {
        if (ThemeRegistry.RemoveCustom(themeId))
        {
            if (string.Equals(SelectedThemeId, themeId, StringComparison.OrdinalIgnoreCase))
                SelectTheme(ThemeManager.DefaultThemeId);
            RebuildThemeList();
            StatusMessage = "Custom theme deleted.";
        }
    }

    private async Task LoadAsync()
    {
        DatabasePath = _exportService.GetDatabasePath();
        var s = await _settingsService.GetAsync();
        NotificationsEnabled = s.NotificationsEnabled;
        QuietHoursEnabled = s.QuietHoursEnabled;
        QuietStartText = MinutesToText(s.QuietHoursStartMinutes);
        QuietEndText = MinutesToText(s.QuietHoursEndMinutes);
        AutoBackupEnabled = s.AutoBackupEnabled;
        AutoBackupRetainCount = s.AutoBackupRetainCount;
        LastBackupText = s.LastAutoBackupAt?.ToString("g") ?? "Never";
        RefreshBackupFolderDisplay(s.CustomBackupFolder);
        EncryptDatabaseAtRest = DatabaseEncryptionManager.IsEncryptionEnabled(App.AppDataDirectory);
        CarryIncompleteDailyToToday = s.CarryIncompleteDailyToToday;
        StartWithWindows = WindowsStartupHelper.IsEnabled() || s.StartWithWindows;
        KeepRunningInTrayOnClose = s.KeepRunningInTrayOnClose;
        var pluginHost = App.Services.GetService<PluginHost>();
        var discoveredCount = pluginHost?.Discovered.Count ?? 0;
        var loadedCount = pluginHost?.Discovered.Count(p => p.IsLoaded) ?? 0;
        PluginsSummaryText = $"Plugin SDK v{TaskDash.Core.Plugins.PluginApiVersion.Current} · {discoveredCount} discovered, {loadedCount} active. Plugins are opt-in and isolated from database credentials.";
        SelectedThemeId = string.IsNullOrWhiteSpace(s.ThemeId)
            ? ThemeManager.DefaultThemeId
            : s.ThemeId;
        CalendarExpandRecurring = s.CalendarExpandRecurring;
        UiDensity = string.IsNullOrWhiteSpace(s.UiDensity) ? DensityManager.Comfortable : s.UiDensity;
        IsCompactDensity = string.Equals(UiDensity, DensityManager.Compact, StringComparison.OrdinalIgnoreCase);
        AnimationsEnabled = s.AnimationsEnabled;
        PageTransitionMs = s.PageTransitionMs is >= 80 and <= 400 ? s.PageTransitionMs : 160;
        UiScalePercentText = (s.UiScalePercent is 100 or 125 or 150 ? s.UiScalePercent : 100).ToString();
        ToastPosition = string.IsNullOrWhiteSpace(s.ToastPosition) ? "bottom-right" : s.ToastPosition;
        UseMicaBackdrop = s.UseMicaBackdrop;
        PomodoroEnabled = s.PomodoroEnabled;
        PomodoroWorkMinutes = s.PomodoroWorkMinutes is >= 5 and <= 180 ? s.PomodoroWorkMinutes : 25;
        PomodoroBreakMinutes = s.PomodoroBreakMinutes is >= 1 and <= 60 ? s.PomodoroBreakMinutes : 5;

        foreach (var t in Themes)
            t.IsSelected = t.Id == SelectedThemeId;
    }

    public void SelectTheme(string themeId)
    {
        if (string.IsNullOrWhiteSpace(themeId)) return;
        SelectedThemeId = themeId;
        foreach (var t in Themes)
            t.IsSelected = t.Id == themeId;

        // Live apply
        ThemeManager.SetTheme(themeId);
        StatusMessage = $"Theme: {ThemeManager.GetDefinition(themeId)?.DisplayName}";

        // Persist theme immediately so restart keeps the choice even if user
        // does not click "Save settings". Other settings still require Save.
        _ = PersistThemeAsync(themeId);
    }

    private async Task PersistThemeAsync(string themeId)
    {
        try
        {
            var s = await _settingsService.GetAsync();
            if (string.Equals(s.ThemeId, themeId, StringComparison.OrdinalIgnoreCase))
                return;
            s.ThemeId = themeId;
            await _settingsService.SaveAsync(s);
        }
        catch
        {
            // Non-fatal: theme is applied for this session either way
        }
    }

    private static string MinutesToText(int minutes)
    {
        minutes = Math.Clamp(minutes, 0, 24 * 60 - 1);
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    private static int TextToMinutes(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var parts = text.Trim().Split(':');
        if (parts.Length < 2) return 0;
        int.TryParse(parts[0], out var h);
        int.TryParse(parts[1], out var m);
        return Math.Clamp(h, 0, 23) * 60 + Math.Clamp(m, 0, 59);
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var s = await _settingsService.GetAsync();
        s.NotificationsEnabled = NotificationsEnabled;
        s.QuietHoursEnabled = QuietHoursEnabled;
        s.QuietHoursStartMinutes = TextToMinutes(QuietStartText);
        s.QuietHoursEndMinutes = TextToMinutes(QuietEndText);
        s.AutoBackupEnabled = AutoBackupEnabled;
        s.AutoBackupRetainCount = Math.Clamp(AutoBackupRetainCount, 1, 20);
        s.ThemeId = SelectedThemeId;
        s.CalendarExpandRecurring = CalendarExpandRecurring;
        s.UiDensity = IsCompactDensity ? DensityManager.Compact : DensityManager.Comfortable;
        s.AnimationsEnabled = AnimationsEnabled;
        s.PageTransitionMs = (int)Math.Clamp(PageTransitionMs, 80, 400);
        s.UiScalePercent = int.TryParse(UiScalePercentText, out var sp) && sp is 100 or 125 or 150 ? sp : 100;
        s.ToastPosition = string.IsNullOrWhiteSpace(ToastPosition) ? "bottom-right" : ToastPosition;
        s.UseMicaBackdrop = UseMicaBackdrop;
        s.CarryIncompleteDailyToToday = CarryIncompleteDailyToToday;
        s.StartWithWindows = StartWithWindows;
        s.KeepRunningInTrayOnClose = KeepRunningInTrayOnClose;
        s.PomodoroEnabled = PomodoroEnabled;
        s.PomodoroWorkMinutes = Math.Clamp(PomodoroWorkMinutes, 5, 180);
        s.PomodoroBreakMinutes = Math.Clamp(PomodoroBreakMinutes, 1, 60);
        await _settingsService.SaveAsync(s);
        App.Services.GetService<FocusTimerService>()?.ConfigurePomodoro(
            s.PomodoroEnabled, s.PomodoroWorkMinutes, s.PomodoroBreakMinutes);
        WindowsStartupHelper.SetEnabled(s.StartWithWindows);
        DensityManager.Apply(s.UiDensity);
        try
        {
            var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
            if (motion != null) motion.Enabled = s.AnimationsEnabled;
        }
        catch { }
        try
        {
            if (System.Windows.Application.Current?.MainWindow is MainWindow mw)
            {
                mw.ApplyBackdropFromSettings(s.UseMicaBackdrop);
                mw.ApplyKeepInTrayFromSettings(s.KeepRunningInTrayOnClose);
                mw.ApplyToastPositionFromSettings(s.ToastPosition);
                mw.ApplyPageTransitionMs(s.PageTransitionMs);
                mw.ApplyUiScaleFromSettings(s.UiScalePercent);
            }
            else
            {
                UiScale.Apply(s.UiScalePercent);
            }
        }
        catch { }
        StatusMessage = "Settings saved.";
        AppEvents.RaiseDataChanged();
    }

    private void RefreshBackupFolderDisplay(string? customFolder)
    {
        var actual = _backupService.GetBackupFolder();
        BackupFolderFull = actual;
        if (string.IsNullOrWhiteSpace(customFolder))
        {
            BackupFolderDisplay = "Default (%LOCALAPPDATA%\\TaskDash\\Backups)";
        }
        else
        {
            var leaf = Path.GetFileName(customFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var parent = Path.GetFileName(Path.GetDirectoryName(customFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "");
            BackupFolderDisplay = string.IsNullOrEmpty(parent) ? customFolder : $"…\\{parent}\\{leaf}";
        }
    }

    [RelayCommand]
    private async Task ChooseBackupFolderAsync()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Choose backup folder",
            InitialDirectory = Directory.Exists(BackupFolderFull) ? BackupFolderFull : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog() != true) return;

        var check = BackupPathValidator.ValidateBackupFolder(dlg.FolderName);
        if (!check.Succeeded)
        {
            StatusMessage = check.Error ?? "Invalid backup folder.";
            App.Services.GetService<IToastService>()?.Warning(StatusMessage);
            return;
        }

        var s = await _settingsService.GetAsync();
        s.CustomBackupFolder = dlg.FolderName;
        await _settingsService.SaveAsync(s);
        RefreshBackupFolderDisplay(s.CustomBackupFolder);
        StatusMessage = $"Backup folder updated: {dlg.FolderName}";
        App.Services.GetService<IToastService>()?.Success("Backup folder updated.");
    }

    [RelayCommand]
    private async Task ResetBackupFolderAsync()
    {
        var s = await _settingsService.GetAsync();
        s.CustomBackupFolder = null;
        await _settingsService.SaveAsync(s);
        RefreshBackupFolderDisplay(null);
        StatusMessage = "Backup folder reset to default AppData location.";
    }

    [RelayCommand]
    private async Task ToggleEncryptionAsync()
    {
        var target = EncryptDatabaseAtRest;
        StatusMessage = target ? "Encrypting database…" : "Decrypting database…";

        var (ok, msg) = await DatabaseEncryptionManager.ConvertDatabaseEncryptionAsync(
            App.DatabasePath,
            App.AppDataDirectory,
            target);

        if (!ok)
        {
            EncryptDatabaseAtRest = DatabaseEncryptionManager.IsEncryptionEnabled(App.AppDataDirectory);
            StatusMessage = msg;
            App.Services.GetService<IToastService>()?.Warning(msg);
            return;
        }

        var s = await _settingsService.GetAsync();
        s.EncryptDatabaseAtRest = target;
        await _settingsService.SaveAsync(s);
        StatusMessage = msg;
        App.Services.GetService<IToastService>()?.Success(msg);
    }

    [RelayCommand]
    private async Task PurgeArchivedAsync()
    {
        var owner = System.Windows.Application.Current?.MainWindow;
        if (!ConfirmDialog.Ask(
                owner,
                "Purge archived tasks",
                "Permanently delete ALL archived tasks and their completion history?",
                "Active tasks will not be affected. This cannot be undone.",
                confirmLabel: "Purge archived",
                isDestructive: true,
                requiredPhrase: "PURGE"))
            return;

        var removed = await _taskService.PurgeArchivedTasksAsync();
        StatusMessage = $"Purged {removed} archived task(s).";
        App.Services.GetService<IToastService>()?.Info(StatusMessage);
        AppEvents.RaiseDataChanged();
    }

    [RelayCommand]
    private async Task WipeAllDataAsync()
    {
        var owner = System.Windows.Application.Current?.MainWindow;
        if (!ConfirmDialog.Ask(
                owner,
                "Wipe all task data",
                "Permanently delete ALL tasks, recurring rules, reminders, tags, and completion history?",
                "Consider creating a JSON backup first. Categories and settings are preserved.",
                confirmLabel: "Wipe everything",
                isDestructive: true,
                requiredPhrase: "WIPE ALL"))
            return;

        await _taskService.WipeAllTaskDataAsync();
        StatusMessage = "All task data wiped.";
        App.Services.GetService<IToastService>()?.Warning("All task data wiped.");
        AppEvents.RaiseDataChanged();
    }

    [RelayCommand]
    private async Task ExportJsonAsync()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export TaskDash JSON",
            Filter = "TaskDash JSON (*.json)|*.json",
            InitialDirectory = _exportService.GetDefaultExportFolder(),
            FileName = $"taskdash-export-{DateTime.Now:yyyyMMdd-HHmmss}.json"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            StatusMessage = "Exporting JSON…";
            var path = await _exportService.ExportJsonAsync(dlg.FileName);
            StatusMessage = $"Saved: {path}";
            App.Services.GetService<IToastService>()?.Success("JSON exported.");
        }
        catch (Exception ex) { StatusMessage = "Export failed: " + ex.Message; }
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export TaskDash CSV",
            Filter = "CSV (*.csv)|*.csv",
            InitialDirectory = _exportService.GetDefaultExportFolder(),
            FileName = $"taskdash-export-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            StatusMessage = "Exporting CSV…";
            var path = await _exportService.ExportCsvAsync(dlg.FileName);
            StatusMessage = $"Saved: {path}";
            App.Services.GetService<IToastService>()?.Success("CSV exported.");
        }
        catch (Exception ex) { StatusMessage = "Export failed: " + ex.Message; }
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        try
        {
            StatusMessage = "Creating JSON backup…";
            var path = await _backupService.CreateJsonBackupAsync(isAutomatic: false);
            StatusMessage = $"Backup saved: {path}";
        }
        catch (Exception ex) { StatusMessage = "Backup failed: " + ex.Message; }
    }

    [RelayCommand]
    private async Task ImportJsonAsync()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "TaskDash JSON (*.json)|*.json|All files (*.*)|*.*",
            Title = "Import TaskDash backup"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            StatusMessage = "Importing…";
            var result = await _backupService.ImportJsonAsync(dlg.FileName, merge: true);
            StatusMessage = result.Message;
            AppEvents.RaiseDataChanged();
        }
        catch (Exception ex) { StatusMessage = "Import failed: " + ex.Message; }
    }

    [RelayCommand]
    private async Task ImportIcsAsync()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "iCalendar (*.ics)|*.ics|All files (*.*)|*.*",
            Title = "Import offline .ics calendar file"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var preview = await _icsService.PreviewAsync(dlg.FileName);
            if (preview.EventCount == 0)
            {
                StatusMessage = "No events or tasks found in this .ics file.";
                return;
            }

            var sample = preview.SampleTitles.Count > 0
                ? "Sample: " + string.Join(", ", preview.SampleTitles.Take(3))
                : null;
            if (!ConfirmDialog.Ask(
                    System.Windows.Application.Current?.MainWindow,
                    "Import .ics file",
                    $"Import {preview.EventCount} item(s) from {Path.GetFileName(dlg.FileName)} into General?",
                    sample,
                    confirmLabel: "Import"))
                return;

            StatusMessage = "Importing .ics…";
            var res = await _icsService.ImportAsync(dlg.FileName, categoryId: null);
            StatusMessage = res.Message;
            App.Services.GetService<IToastService>()?.Success(res.Message);
            AppEvents.RaiseDataChanged();
        }
        catch (Exception ex) { StatusMessage = "ICS import failed: " + ex.Message; }
    }

    [RelayCommand]
    private void OpenPluginsFolder()
    {
        Directory.CreateDirectory(PluginHost.PluginsRoot);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = PluginHost.PluginsRoot,
            UseShellExecute = true
        });
    }

    [RelayCommand]
    private void OpenAppGuide()
    {
        new OnboardingWindow(isReplay: true)
        {
            Owner = System.Windows.Application.Current?.MainWindow
        }.ShowDialog();
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        var path = Path.GetDirectoryName(DatabasePath);
        if (path != null && Directory.Exists(path))
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
    }
}
