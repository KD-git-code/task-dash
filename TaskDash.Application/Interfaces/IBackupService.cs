namespace TaskDash.Application.Interfaces;

public interface IBackupService
{
    /// <summary>Write a JSON snapshot. Returns the file path.</summary>
    Task<string> CreateJsonBackupAsync(string? targetFolder = null, bool isAutomatic = false);

    /// <summary>If auto-backup is enabled and due, create one and prune old automatic snapshots.</summary>
    Task<string?> RunAutoBackupIfDueAsync(TimeSpan? minInterval = null);

    /// <summary>Keep only the newest <paramref name="retainCount"/> automatic JSON backups.</summary>
    void PruneAutomaticBackups(int retainCount = 3);

    /// <summary>Import tasks/instances/categories/tags from a TaskDash JSON export.</summary>
    Task<ImportResult> ImportJsonAsync(string filePath, bool merge = true);

    string GetBackupFolder();
    IReadOnlyList<string> ListAutomaticBackups();
}

public class ImportResult
{
    public int TasksImported { get; set; }
    public int InstancesImported { get; set; }
    public int CategoriesImported { get; set; }
    public string Message { get; set; } = "";
}
