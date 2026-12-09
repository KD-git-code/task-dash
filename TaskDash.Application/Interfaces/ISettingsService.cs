using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public interface ISettingsService
{
    Task<AppSettings> GetAsync();
    Task SaveAsync(AppSettings settings);

    /// <summary>True when notifications should be suppressed right now.</summary>
    Task<bool> AreNotificationsSuppressedAsync(DateTime? now = null);
}
