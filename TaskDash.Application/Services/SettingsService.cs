using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class SettingsService : ISettingsService
{
    private readonly IDbContextFactory<TaskDashDbContext> _dbFactory;

    public SettingsService(IDbContextFactory<TaskDashDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    private TaskDashDbContext CreateDb() => _dbFactory.CreateDbContext();

    public async Task<AppSettings> GetAsync()
    {
        await using var db = CreateDb();
        var s = await db.AppSettings.FirstOrDefaultAsync(x => x.Id == AppSettings.DefaultId);
        if (s != null)
        {
            if (string.IsNullOrWhiteSpace(s.ThemeId))
                s.ThemeId = "midnight-indigo";
            if (string.IsNullOrWhiteSpace(s.UiDensity))
                s.UiDensity = "comfortable";
            if (string.IsNullOrWhiteSpace(s.ToastPosition))
                s.ToastPosition = "bottom-right";
            if (string.IsNullOrWhiteSpace(s.LastView))
                s.LastView = "Today";
            if (s.UiScalePercent is not (100 or 125 or 150))
                s.UiScalePercent = 100;
            if (s.PageTransitionMs < 80 || s.PageTransitionMs > 400)
                s.PageTransitionMs = 160;
            return s;
        }

        var created = new AppSettings();
        db.AppSettings.Add(created);
        await db.SaveChangesAsync();
        return created;
    }

    public async Task SaveAsync(AppSettings settings)
    {
        await using var db = CreateDb();
        settings.Id = AppSettings.DefaultId;
        var existing = await db.AppSettings.FirstOrDefaultAsync(x => x.Id == AppSettings.DefaultId);
        if (existing == null)
        {
            db.AppSettings.Add(settings);
        }
        else
        {
            existing.NotificationsEnabled = settings.NotificationsEnabled;
            existing.QuietHoursEnabled = settings.QuietHoursEnabled;
            existing.QuietHoursStartMinutes = settings.QuietHoursStartMinutes;
            existing.QuietHoursEndMinutes = settings.QuietHoursEndMinutes;
            existing.AutoBackupEnabled = settings.AutoBackupEnabled;
            existing.AutoBackupRetainCount = Math.Clamp(settings.AutoBackupRetainCount, 1, 20);
            existing.LastAutoBackupAt = settings.LastAutoBackupAt;
            existing.ThemeId = string.IsNullOrWhiteSpace(settings.ThemeId) ? "midnight-indigo" : settings.ThemeId;
            existing.CalendarExpandRecurring = settings.CalendarExpandRecurring;
            existing.UiDensity = string.IsNullOrWhiteSpace(settings.UiDensity) ? "comfortable" : settings.UiDensity;
            existing.UseMicaBackdrop = settings.UseMicaBackdrop;
            existing.AnimationsEnabled = settings.AnimationsEnabled;
            existing.PageTransitionMs = Math.Clamp(settings.PageTransitionMs is 0 ? 160 : settings.PageTransitionMs, 80, 400);
            existing.UiScalePercent = settings.UiScalePercent is 100 or 125 or 150 ? settings.UiScalePercent : 100;
            existing.ToastPosition = string.IsNullOrWhiteSpace(settings.ToastPosition) ? "bottom-right" : settings.ToastPosition;
            existing.LastView = string.IsNullOrWhiteSpace(settings.LastView) ? "Today" : settings.LastView;
            existing.WindowWidth = settings.WindowWidth;
            existing.WindowHeight = settings.WindowHeight;
            existing.WindowLeft = settings.WindowLeft;
            existing.WindowTop = settings.WindowTop;
            existing.WindowMaximized = settings.WindowMaximized;
            existing.TasksFilterJson = settings.TasksFilterJson;
            existing.RestoreHotkey = settings.RestoreHotkey ?? "Ctrl+Shift+T";
            existing.CustomBackupFolder = string.IsNullOrWhiteSpace(settings.CustomBackupFolder)
                ? null : settings.CustomBackupFolder.Trim();
            existing.EncryptDatabaseAtRest = settings.EncryptDatabaseAtRest;
            existing.CarryIncompleteDailyToToday = settings.CarryIncompleteDailyToToday;
            existing.StartWithWindows = settings.StartWithWindows;
            existing.KeepRunningInTrayOnClose = settings.KeepRunningInTrayOnClose;
            existing.HasCompletedOnboarding = settings.HasCompletedOnboarding;
        }
        await db.SaveChangesAsync();
    }

    public async Task<bool> AreNotificationsSuppressedAsync(DateTime? now = null)
    {
        var s = await GetAsync();
        if (!s.NotificationsEnabled) return true;
        if (!s.QuietHoursEnabled) return false;

        var t = now ?? DateTime.Now;
        var minutes = t.Hour * 60 + t.Minute;
        var start = s.QuietHoursStartMinutes;
        var end = s.QuietHoursEndMinutes;
        if (start == end) return true;
        if (start < end)
            return minutes >= start && minutes < end;
        return minutes >= start || minutes < end;
    }
}
