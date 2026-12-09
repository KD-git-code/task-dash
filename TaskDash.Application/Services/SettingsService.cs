using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class SettingsService : ISettingsService
{
    private readonly TaskDashDbContext _db;

    public SettingsService(TaskDashDbContext db)
    {
        _db = db;
    }

    public async Task<AppSettings> GetAsync()
    {
        var s = await _db.AppSettings.FirstOrDefaultAsync(x => x.Id == AppSettings.DefaultId);
        if (s != null)
        {
            // Guard against null ThemeId from older DBs / partial migrations
            if (string.IsNullOrWhiteSpace(s.ThemeId))
                s.ThemeId = "midnight-indigo";
            if (string.IsNullOrWhiteSpace(s.UiDensity))
                s.UiDensity = "comfortable";
            return s;
        }

        s = new AppSettings { Id = AppSettings.DefaultId };
        _db.AppSettings.Add(s);
        await _db.SaveChangesAsync();
        return s;
    }

    public async Task SaveAsync(AppSettings settings)
    {
        settings.Id = AppSettings.DefaultId;
        var existing = await _db.AppSettings.FirstOrDefaultAsync(x => x.Id == AppSettings.DefaultId);
        if (existing == null)
        {
            _db.AppSettings.Add(settings);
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
            existing.ThemeId = string.IsNullOrWhiteSpace(settings.ThemeId)
                ? "midnight-indigo"
                : settings.ThemeId;
            existing.CalendarExpandRecurring = settings.CalendarExpandRecurring;
            existing.UiDensity = string.IsNullOrWhiteSpace(settings.UiDensity) ? "comfortable" : settings.UiDensity;
            existing.UseMicaBackdrop = settings.UseMicaBackdrop;
        }
        await _db.SaveChangesAsync();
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

        // Window that does not cross midnight
        if (start == end) return true; // treat equal as full-day quiet
        if (start < end)
            return minutes >= start && minutes < end;

        // Spans midnight (e.g. 22:00–07:00)
        return minutes >= start || minutes < end;
    }
}
