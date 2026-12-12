using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Themes;

namespace TaskDash.UI.ViewModels;

public partial class ThemeOptionVm : ObservableObject
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required Color BaseColor { get; init; }
    public required Color SecondaryColor { get; init; }
    public required Color AccentColor { get; init; }

    [ObservableProperty] private bool _isSelected;
}

public partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly IExportService _exportService;
    private readonly IBackupService _backupService;

    [ObservableProperty] private string _databasePath = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _notificationsEnabled = true;
    [ObservableProperty] private bool _quietHoursEnabled;
    [ObservableProperty] private string _quietStartText = "22:00";
    [ObservableProperty] private string _quietEndText = "07:00";
    [ObservableProperty] private bool _autoBackupEnabled = true;
    [ObservableProperty] private int _autoBackupRetainCount = 3;
    [ObservableProperty] private string _lastBackupText = "Never";
    [ObservableProperty] private string _selectedThemeId = ThemeManager.DefaultThemeId;
    [ObservableProperty] private bool _calendarExpandRecurring;
    [ObservableProperty] private string _uiDensity = DensityManager.Comfortable;
    [ObservableProperty] private bool _useMicaBackdrop = true;
    [ObservableProperty] private bool _isCompactDensity;
    [ObservableProperty] private bool _animationsEnabled = true;
    [ObservableProperty] private double _pageTransitionMs = 160;
    [ObservableProperty] private string _uiScalePercentText = "100";
    [ObservableProperty] private string _toastPosition = "bottom-right";

    public ObservableCollection<ThemeOptionVm> Themes { get; } = new();

    public SettingsViewModel()
    {
        _settingsService = App.Services.GetRequiredService<ISettingsService>();
        _exportService = App.Services.GetRequiredService<IExportService>();
        _backupService = App.Services.GetRequiredService<IBackupService>();

        foreach (var def in ThemeManager.AllThemes)
        {
            Themes.Add(new ThemeOptionVm
            {
                Id = def.Id,
                DisplayName = def.DisplayName,
                Description = def.Description,
                BaseColor = (Color)System.Windows.Media.ColorConverter.ConvertFromString(def.BaseHex)!,
                SecondaryColor = (Color)System.Windows.Media.ColorConverter.ConvertFromString(def.SecondaryHex)!,
                AccentColor = (Color)System.Windows.Media.ColorConverter.ConvertFromString(def.AccentHex)!,
                IsSelected = def.Id == ThemeManager.CurrentId
            });
        }

        _ = LoadAsync();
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
        await _settingsService.SaveAsync(s);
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
                var dark = !(ThemeManager.Current.Definition.IsLight);
                WindowBackdrop.Apply(mw, s.UseMicaBackdrop, dark);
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

    [RelayCommand]
    private async Task ExportJsonAsync()
    {
        try
        {
            StatusMessage = "Exporting JSON…";
            var path = await _exportService.ExportJsonAsync();
            StatusMessage = $"Saved: {path}";
        }
        catch (Exception ex) { StatusMessage = "Export failed: " + ex.Message; }
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        try
        {
            StatusMessage = "Exporting CSV…";
            var path = await _exportService.ExportCsvAsync();
            StatusMessage = $"Saved: {path}";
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
