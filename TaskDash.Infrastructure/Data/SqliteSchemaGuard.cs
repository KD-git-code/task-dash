using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskDash.Infrastructure.Data;

/// <summary>
/// Post-migration repair for SQLite databases whose __EFMigrationsHistory is ahead of the
/// physical schema (e.g. ad-hoc ALTERs, partial applies, or a marked M4 migration that never ran).
/// Additive only: adds missing columns/tables; never drops data.
/// </summary>
public static class SqliteSchemaGuard
{
    /// <summary>
    /// Ensures the live schema matches the M3/M4 model columns the app queries.
    /// Call after <see cref="RelationalDatabaseFacadeExtensions.Migrate"/>.
    /// </summary>
    /// <returns>True if the schema is valid (or was successfully repaired).</returns>
    public static async Task<bool> EnsureCurrentSchemaAsync(
        TaskDashDbContext db,
        ILogger? log = null,
        CancellationToken cancellationToken = default)
    {
        if (!db.Database.IsSqlite())
            return true;

        try
        {
            var repaired = false;

            // ---- Tasks ----
            repaired |= await EnsureColumnAsync(db, "Tasks", "EstimatedMinutes",
                "ALTER TABLE \"Tasks\" ADD COLUMN \"EstimatedMinutes\" INTEGER NULL", log, cancellationToken);
            repaired |= await EnsureColumnAsync(db, "Tasks", "DeferredCount",
                "ALTER TABLE \"Tasks\" ADD COLUMN \"DeferredCount\" INTEGER NOT NULL DEFAULT 0", log, cancellationToken);
            repaired |= await EnsureColumnAsync(db, "Tasks", "SortOrder",
                "ALTER TABLE \"Tasks\" ADD COLUMN \"SortOrder\" INTEGER NOT NULL DEFAULT 0", log, cancellationToken);

            // ---- TaskSubtasks ----
            if (!await TableExistsAsync(db, "TaskSubtasks", cancellationToken))
            {
                log?.LogWarning("Schema repair: creating missing table TaskSubtasks");
                await db.Database.ExecuteSqlRawAsync(
                    """
                    CREATE TABLE "TaskSubtasks" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_TaskSubtasks" PRIMARY KEY,
                        "TaskItemId" TEXT NOT NULL,
                        "Title" TEXT NOT NULL,
                        "IsCompleted" INTEGER NOT NULL DEFAULT 0,
                        "SortOrder" INTEGER NOT NULL DEFAULT 0,
                        "CreatedAt" TEXT NOT NULL,
                        CONSTRAINT "FK_TaskSubtasks_Tasks_TaskItemId"
                            FOREIGN KEY ("TaskItemId") REFERENCES "Tasks" ("Id") ON DELETE CASCADE
                    );
                    """,
                    cancellationToken);
                await db.Database.ExecuteSqlRawAsync(
                    """
                    CREATE INDEX "IX_TaskSubtasks_TaskItemId_SortOrder"
                        ON "TaskSubtasks" ("TaskItemId", "SortOrder");
                    """,
                    cancellationToken);
                repaired = true;
            }

            // ---- TaskInstances ----
            repaired |= await EnsureColumnAsync(db, "TaskInstances", "ActualMinutes",
                "ALTER TABLE \"TaskInstances\" ADD COLUMN \"ActualMinutes\" INTEGER NULL", log, cancellationToken);

            // ---- RecurrenceRules ----
            repaired |= await EnsureColumnAsync(db, "RecurrenceRules", "MonthlyMode",
                "ALTER TABLE \"RecurrenceRules\" ADD COLUMN \"MonthlyMode\" INTEGER NOT NULL DEFAULT 0", log, cancellationToken);
            repaired |= await EnsureColumnAsync(db, "RecurrenceRules", "Weekday",
                "ALTER TABLE \"RecurrenceRules\" ADD COLUMN \"Weekday\" INTEGER NULL", log, cancellationToken);

            // ---- Reminders ----
            repaired |= await EnsureColumnAsync(db, "Reminders", "LastTriggeredAt",
                "ALTER TABLE \"Reminders\" ADD COLUMN \"LastTriggeredAt\" TEXT NULL", log, cancellationToken);
            repaired |= await EnsureColumnAsync(db, "Reminders", "SnoozeUntil",
                "ALTER TABLE \"Reminders\" ADD COLUMN \"SnoozeUntil\" TEXT NULL", log, cancellationToken);

            // ---- TaskDependencies ----
            if (!await TableExistsAsync(db, "TaskDependencies", cancellationToken))
            {
                log?.LogWarning("Schema repair: creating missing table TaskDependencies");
                await db.Database.ExecuteSqlRawAsync(
                    """
                    CREATE TABLE "TaskDependencies" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_TaskDependencies" PRIMARY KEY,
                        "DependentTaskId" TEXT NOT NULL,
                        "PrerequisiteTaskId" TEXT NOT NULL,
                        CONSTRAINT "FK_TaskDependencies_Tasks_DependentTaskId"
                            FOREIGN KEY ("DependentTaskId") REFERENCES "Tasks" ("Id") ON DELETE CASCADE,
                        CONSTRAINT "FK_TaskDependencies_Tasks_PrerequisiteTaskId"
                            FOREIGN KEY ("PrerequisiteTaskId") REFERENCES "Tasks" ("Id") ON DELETE RESTRICT
                    );
                    """,
                    cancellationToken);
                await db.Database.ExecuteSqlRawAsync(
                    """
                    CREATE UNIQUE INDEX "IX_TaskDependencies_DependentTaskId_PrerequisiteTaskId"
                        ON "TaskDependencies" ("DependentTaskId", "PrerequisiteTaskId");
                    """,
                    cancellationToken);
                await db.Database.ExecuteSqlRawAsync(
                    """
                    CREATE INDEX "IX_TaskDependencies_PrerequisiteTaskId"
                        ON "TaskDependencies" ("PrerequisiteTaskId");
                    """,
                    cancellationToken);
                repaired = true;
            }

            // ---- AppSettings (table may exist from older ad-hoc path with fewer columns) ----
            if (!await TableExistsAsync(db, "AppSettings", cancellationToken))
            {
                log?.LogWarning("Schema repair: creating missing table AppSettings");
                await db.Database.ExecuteSqlRawAsync(
                    """
                    CREATE TABLE "AppSettings" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_AppSettings" PRIMARY KEY,
                        "NotificationsEnabled" INTEGER NOT NULL,
                        "QuietHoursEnabled" INTEGER NOT NULL,
                        "QuietHoursStartMinutes" INTEGER NOT NULL,
                        "QuietHoursEndMinutes" INTEGER NOT NULL,
                        "AutoBackupEnabled" INTEGER NOT NULL,
                        "AutoBackupRetainCount" INTEGER NOT NULL,
                        "LastAutoBackupAt" TEXT NULL,
                        "ThemeId" TEXT NOT NULL,
                        "CalendarExpandRecurring" INTEGER NOT NULL,
                        "UiDensity" TEXT NOT NULL,
                        "UseMicaBackdrop" INTEGER NOT NULL,
                        "AnimationsEnabled" INTEGER NOT NULL,
                        "PageTransitionMs" INTEGER NOT NULL,
                        "UiScalePercent" INTEGER NOT NULL,
                        "ToastPosition" TEXT NOT NULL,
                        "LastView" TEXT NOT NULL,
                        "WindowWidth" REAL NOT NULL,
                        "WindowHeight" REAL NOT NULL,
                        "WindowLeft" REAL NOT NULL,
                        "WindowTop" REAL NOT NULL,
                        "WindowMaximized" INTEGER NOT NULL,
                        "TasksFilterJson" TEXT NULL,
                        "RestoreHotkey" TEXT NOT NULL
                    );
                    """,
                    cancellationToken);
                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AppSettings" (
                        "Id", "NotificationsEnabled", "QuietHoursEnabled", "QuietHoursStartMinutes", "QuietHoursEndMinutes",
                        "AutoBackupEnabled", "AutoBackupRetainCount", "LastAutoBackupAt", "ThemeId", "CalendarExpandRecurring",
                        "UiDensity", "UseMicaBackdrop", "AnimationsEnabled", "PageTransitionMs", "UiScalePercent",
                        "ToastPosition", "LastView", "WindowWidth", "WindowHeight", "WindowLeft", "WindowTop",
                        "WindowMaximized", "TasksFilterJson", "RestoreHotkey"
                    ) VALUES (
                        '00000000-0000-0000-0000-000000000001', 1, 0, 1320, 420,
                        1, 3, NULL, 'midnight-indigo', 0,
                        'comfortable', 1, 1, 160, 100,
                        'bottom-right', 'Today', 1180.0, 720.0, 0.0, 0.0,
                        0, NULL, 'Ctrl+Shift+T'
                    );
                    """,
                    cancellationToken);
                repaired = true;
            }
            else
            {
                // Additive column repair for partially upgraded AppSettings rows
                var settingsColumns = new (string Name, string Sql)[]
                {
                    ("ThemeId", "ALTER TABLE \"AppSettings\" ADD COLUMN \"ThemeId\" TEXT NOT NULL DEFAULT 'midnight-indigo'"),
                    ("CalendarExpandRecurring", "ALTER TABLE \"AppSettings\" ADD COLUMN \"CalendarExpandRecurring\" INTEGER NOT NULL DEFAULT 0"),
                    ("UiDensity", "ALTER TABLE \"AppSettings\" ADD COLUMN \"UiDensity\" TEXT NOT NULL DEFAULT 'comfortable'"),
                    ("UseMicaBackdrop", "ALTER TABLE \"AppSettings\" ADD COLUMN \"UseMicaBackdrop\" INTEGER NOT NULL DEFAULT 1"),
                    ("AnimationsEnabled", "ALTER TABLE \"AppSettings\" ADD COLUMN \"AnimationsEnabled\" INTEGER NOT NULL DEFAULT 1"),
                    ("PageTransitionMs", "ALTER TABLE \"AppSettings\" ADD COLUMN \"PageTransitionMs\" INTEGER NOT NULL DEFAULT 160"),
                    ("UiScalePercent", "ALTER TABLE \"AppSettings\" ADD COLUMN \"UiScalePercent\" INTEGER NOT NULL DEFAULT 100"),
                    ("ToastPosition", "ALTER TABLE \"AppSettings\" ADD COLUMN \"ToastPosition\" TEXT NOT NULL DEFAULT 'bottom-right'"),
                    ("LastView", "ALTER TABLE \"AppSettings\" ADD COLUMN \"LastView\" TEXT NOT NULL DEFAULT 'Today'"),
                    ("WindowWidth", "ALTER TABLE \"AppSettings\" ADD COLUMN \"WindowWidth\" REAL NOT NULL DEFAULT 1180"),
                    ("WindowHeight", "ALTER TABLE \"AppSettings\" ADD COLUMN \"WindowHeight\" REAL NOT NULL DEFAULT 720"),
                    ("WindowLeft", "ALTER TABLE \"AppSettings\" ADD COLUMN \"WindowLeft\" REAL NOT NULL DEFAULT 0"),
                    ("WindowTop", "ALTER TABLE \"AppSettings\" ADD COLUMN \"WindowTop\" REAL NOT NULL DEFAULT 0"),
                    ("WindowMaximized", "ALTER TABLE \"AppSettings\" ADD COLUMN \"WindowMaximized\" INTEGER NOT NULL DEFAULT 0"),
                    ("TasksFilterJson", "ALTER TABLE \"AppSettings\" ADD COLUMN \"TasksFilterJson\" TEXT NULL"),
                    ("RestoreHotkey", "ALTER TABLE \"AppSettings\" ADD COLUMN \"RestoreHotkey\" TEXT NOT NULL DEFAULT 'Ctrl+Shift+T'"),
                    ("LastAutoBackupAt", "ALTER TABLE \"AppSettings\" ADD COLUMN \"LastAutoBackupAt\" TEXT NULL"),
                    ("CustomBackupFolder", "ALTER TABLE \"AppSettings\" ADD COLUMN \"CustomBackupFolder\" TEXT NULL"),
                    ("EncryptDatabaseAtRest", "ALTER TABLE \"AppSettings\" ADD COLUMN \"EncryptDatabaseAtRest\" INTEGER NOT NULL DEFAULT 0"),
                    ("CarryIncompleteDailyToToday", "ALTER TABLE \"AppSettings\" ADD COLUMN \"CarryIncompleteDailyToToday\" INTEGER NOT NULL DEFAULT 0"),
                    ("StartWithWindows", "ALTER TABLE \"AppSettings\" ADD COLUMN \"StartWithWindows\" INTEGER NOT NULL DEFAULT 0"),
                    ("KeepRunningInTrayOnClose", "ALTER TABLE \"AppSettings\" ADD COLUMN \"KeepRunningInTrayOnClose\" INTEGER NOT NULL DEFAULT 1"),
                    ("HasCompletedOnboarding", "ALTER TABLE \"AppSettings\" ADD COLUMN \"HasCompletedOnboarding\" INTEGER NOT NULL DEFAULT 0"),
                    ("PomodoroEnabled", "ALTER TABLE \"AppSettings\" ADD COLUMN \"PomodoroEnabled\" INTEGER NOT NULL DEFAULT 0"),
                    ("PomodoroWorkMinutes", "ALTER TABLE \"AppSettings\" ADD COLUMN \"PomodoroWorkMinutes\" INTEGER NOT NULL DEFAULT 25"),
                    ("PomodoroBreakMinutes", "ALTER TABLE \"AppSettings\" ADD COLUMN \"PomodoroBreakMinutes\" INTEGER NOT NULL DEFAULT 5"),
                    ("SavedViewsJson", "ALTER TABLE \"AppSettings\" ADD COLUMN \"SavedViewsJson\" TEXT NULL"),
                };

                foreach (var (name, sql) in settingsColumns)
                    repaired |= await EnsureColumnAsync(db, "AppSettings", name, sql, log, cancellationToken);
            }

            // Final validation of the column that crashed TodayView
            if (!await ColumnExistsAsync(db, "Tasks", "EstimatedMinutes", cancellationToken))
            {
                log?.LogError("Schema repair failed: Tasks.EstimatedMinutes still missing after ALTER attempts");
                return false;
            }

            if (repaired)
                log?.LogInformation("SQLite schema repair completed (additive)");
            else
                log?.LogInformation("SQLite schema validated — no repair needed");

            return true;
        }
        catch (Exception ex)
        {
            log?.LogError(ex, "SQLite schema repair failed");
            return false;
        }
    }

    /// <summary>
    /// Enables WAL journaling + NORMAL sync + foreign keys for crash resilience and non-blocking reads.
    /// </summary>
    public static async Task EnableWalModeAsync(TaskDashDbContext db, ILogger? log = null)
    {
        if (!db.Database.IsSqlite()) return;
        try
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA foreign_keys=ON;");
            log?.LogInformation("SQLite WAL mode enabled");
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "Could not enable WAL mode");
        }
    }

    /// <summary>
    /// Runs PRAGMA quick_check; returns true iff SQLite reports "ok".
    /// </summary>
    public static async Task<bool> CheckIntegrityAsync(TaskDashDbContext db, ILogger? log = null)
    {
        if (!db.Database.IsSqlite()) return true;
        try
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                await conn.OpenAsync();

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA quick_check;";
            var result = (await cmd.ExecuteScalarAsync())?.ToString();
            var ok = string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase);
            if (!ok)
                log?.LogError("SQLite PRAGMA quick_check failed: {Result}", result);
            else
                log?.LogInformation("SQLite integrity quick_check passed");
            return ok;
        }
        catch (Exception ex)
        {
            log?.LogError(ex, "SQLite integrity quick_check threw");
            return false;
        }
    }

    /// <summary>
    /// Flushes WAL into the main .db file prior to copying for pre-migration or encryption snapshots.
    /// </summary>
    public static async Task CheckpointWalAsync(TaskDashDbContext db, ILogger? log = null)
    {
        if (!db.Database.IsSqlite()) return;
        try
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(TRUNCATE);");
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "WAL checkpoint failed");
        }
    }

    /// <summary>
    /// Copies taskdash.db before applying pending EF migrations and prunes older snapshots.
    /// </summary>
    public static string? BackupBeforeMigration(string dbPath, ILogger? log = null, int retainCount = 3)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
                return null;

            var dir = Path.GetDirectoryName(dbPath) ?? ".";
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var backupPath = Path.Combine(dir, $"taskdash.pre-migration-{stamp}.db");
            File.Copy(dbPath, backupPath, overwrite: true);
            log?.LogInformation("Created pre-migration database snapshot: {BackupPath}", backupPath);

            var existing = Directory.GetFiles(dir, "taskdash.pre-migration-*.db")
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.CreationTimeUtc)
                .ToList();
            foreach (var old in existing.Skip(Math.Max(1, retainCount)))
            {
                try { old.Delete(); } catch { }
            }

            return backupPath;
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "Pre-migration database snapshot failed");
            return null;
        }
    }

    /// <summary>
    /// Copies <paramref name="dbPath"/> to a timestamped sibling before destructive recreate.
    /// </summary>
    public static string? TryBackupDatabaseFile(string dbPath, ILogger? log = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
                return null;

            var dir = Path.GetDirectoryName(dbPath) ?? ".";
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var backupPath = Path.Combine(dir, $"taskdash.backup-{stamp}.db");
            File.Copy(dbPath, backupPath, overwrite: false);
            log?.LogWarning("Backed up database to {BackupPath} before recreate", backupPath);
            return backupPath;
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "Database backup before recreate failed");
            return null;
        }
    }

    private static async Task<bool> EnsureColumnAsync(
        TaskDashDbContext db,
        string table,
        string column,
        string alterSql,
        ILogger? log,
        CancellationToken cancellationToken)
    {
        if (await ColumnExistsAsync(db, table, column, cancellationToken))
            return false;

        log?.LogWarning("Schema repair: adding missing column {Table}.{Column}", table, column);
        await db.Database.ExecuteSqlRawAsync(alterSql, cancellationToken);
        return true;
    }

    private static async Task<bool> TableExistsAsync(
        TaskDashDbContext db,
        string table,
        CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $name LIMIT 1;";
        var p = cmd.CreateParameter();
        p.ParameterName = "$name";
        p.Value = table;
        cmd.Parameters.Add(p);

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return result != null && result != DBNull.Value;
    }

    private static async Task<bool> ColumnExistsAsync(
        TaskDashDbContext db,
        string table,
        string column,
        CancellationToken cancellationToken)
    {
        // PRAGMA table_info does not accept bound parameters for the table name;
        // table names are fixed constants from our model, never user input.
        if (!IsSafeIdentifier(table) || !IsSafeIdentifier(column))
            throw new ArgumentException("Invalid identifier for schema check.");

        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info(\"{table}\");";

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            // column name is ordinal 1
            var name = reader.GetString(1);
            if (string.Equals(name, column, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool IsSafeIdentifier(string value) =>
        !string.IsNullOrEmpty(value)
        && value.All(c => char.IsLetterOrDigit(c) || c == '_');
}
