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
    public int QuietHoursStartMinutes { get; set; } = 22 * 60;
    public int QuietHoursEndMinutes { get; set; } = 7 * 60;

    // Automatic JSON backups
    public bool AutoBackupEnabled { get; set; } = true;
    public int AutoBackupRetainCount { get; set; } = 3;
    public DateTime? LastAutoBackupAt { get; set; }

    public string ThemeId { get; set; } = "midnight-indigo";
    public bool CalendarExpandRecurring { get; set; }
    public string UiDensity { get; set; } = "comfortable";
    public bool UseMicaBackdrop { get; set; } = true;

    // ---- M3 interaction / motion / a11y ----

    /// <summary>When false, all motion services no-op (instant state).</summary>
    public bool AnimationsEnabled { get; set; } = true;

    /// <summary>Page enter/exit transition duration in ms (clamped ~80–400). Default matches prior in-fade.</summary>
    public int PageTransitionMs { get; set; } = 160;

    /// <summary>100 | 125 | 150 — scales UI via layout transform + font tokens.</summary>
    public int UiScalePercent { get; set; } = 100;

    /// <summary>bottom-right | bottom-left | top-right | top-left</summary>
    public string ToastPosition { get; set; } = "bottom-right";

    /// <summary>Last main view tag: Today, Tasks, Planning, Calendar, Analytics, Settings</summary>
    public string LastView { get; set; } = "Today";

    public double WindowWidth { get; set; } = 1180;
    public double WindowHeight { get; set; } = 720;
    // 0 = unset (do not restore position). Avoid NaN: SQLite/EF seed reject non-finite REAL values.
    public double WindowLeft { get; set; } = 0;
    public double WindowTop { get; set; } = 0;
    public bool WindowMaximized { get; set; }

    /// <summary>Serialized Tasks filter snapshot (simple string, optional).</summary>
    public string? TasksFilterJson { get; set; }

    /// <summary>Global hotkey to restore from tray, e.g. "Win+Ctrl+T". Empty = disabled.</summary>
    public string RestoreHotkey { get; set; } = "Win+Ctrl+T";

    // ---- M6 / v1.1.0 Pomodoro & Views ----
    public bool PomodoroEnabled { get; set; }
    public int PomodoroWorkMinutes { get; set; } = 25;
    public int PomodoroBreakMinutes { get; set; } = 5;
    public string? SavedViewsJson { get; set; }

    // ---- M5 security, data & reliability ----

    /// <summary>Optional user-chosen backup folder. Null/empty = default AppData\TaskDash\Backups.</summary>
    public string? CustomBackupFolder { get; set; }

    /// <summary>Whether taskdash.db is encrypted at rest with SQLCipher + DPAPI key.</summary>
    public bool EncryptDatabaseAtRest { get; set; }

    // ---- M6 product depth & distribution ----

    /// <summary>When true, past open Daily instances in the current week are marked Skipped instead of piling in Overdue.</summary>
    public bool CarryIncompleteDailyToToday { get; set; }

    /// <summary>Launch TaskDash automatically on Windows login (minimized to tray).</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>When true, clicking Close (X) hides TaskDash to the system tray instead of exiting.</summary>
    public bool KeepRunningInTrayOnClose { get; set; } = true;

    /// <summary>True once the user has completed or dismissed the first-run introduction wizard.</summary>
    public bool HasCompletedOnboarding { get; set; }
}
