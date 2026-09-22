namespace TaskDash.Application.Interfaces;

public interface IExportService
{
    /// <summary>Export all tasks + instances to JSON. Returns full file path written.</summary>
    Task<string> ExportJsonAsync(string? targetPath = null);

    /// <summary>Export instances to CSV. Returns full file path written.</summary>
    Task<string> ExportCsvAsync(string? targetPath = null);

    /// <summary>Copy the live SQLite DB to a timestamped backup file.</summary>
    Task<string> BackupDatabaseAsync(string? targetFolder = null);

    string GetDatabasePath();
    string GetDefaultExportFolder();
}
