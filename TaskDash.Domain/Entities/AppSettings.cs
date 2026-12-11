namespace TaskDash.Domain.Entities;

/// <summary>
/// Singleton-style app settings row (Id is always fixed).
/// </summary>
public class AppSettings
{
    public static readonly Guid DefaultId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public Guid Id { get; set; } = DefaultId;

    // Notifications
    public bool NotificationsEnabled { get; set; } = true;
    public bool QuietHoursEnabled { get; set; }
    /// <summary>Minutes from midnight (0–1439). Example: 22:00 = 1320.</summary>
    public int QuietHoursStartMinutes { get; set; } = 22 * 60;
    /// <summary>Minutes from midnight. Example: 07:00 = 420. Can be less than start (spans midnight).</summary>
    public int QuietHoursEndMinutes { get; set; } = 7 * 60;

    // Automatic JSON backups
    public bool AutoBackupEnabled { get; set; } = true;
    /// <summary>How many automatic JSON snapshots to keep (default 3).</summary>
    public int AutoBackupRetainCount { get; set; } = 3;
    public DateTime? LastAutoBackupAt { get; set; }

    /// <summary>
    /// Selected UI colour theme id (see ThemeManager). Defaults to "midnight-indigo".
    /// </summary>
    public string ThemeId { get; set; } = "midnight-indigo";

    /// <summary>
    /// When true, calendar may generate recurring/daily instances far outside the
    /// visible month (historical + long future). When false (default), calendar
    /// only materialises the viewed month.
    /// </summary>
    public bool CalendarExpandRecurring { get; set; }

    /// <summary>comfortable | compact — drives spacing/row density resources.</summary>
    public string UiDensity { get; set; } = "comfortable";

    /// <summary>When true and supported, main window uses Windows 11 Mica backdrop.</summary>
    public bool UseMicaBackdrop { get; set; } = true;
}

