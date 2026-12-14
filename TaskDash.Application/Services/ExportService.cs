using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Common;
using TaskDash.Application.Interfaces;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class ExportService : IExportService
{
    private readonly IDbContextFactory<TaskDashDbContext> _dbFactory;

    public ExportService(IDbContextFactory<TaskDashDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    private TaskDashDbContext CreateDb() => _dbFactory.CreateDbContext();

    public string GetDatabasePath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash", "taskdash.db");
    }

    public string GetDefaultExportFolder()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TaskDash");
        Directory.CreateDirectory(folder);
        return folder;
    }

    public async Task<string> ExportJsonAsync(string? targetPath = null)
    {
        await using var db = CreateDb();
        var tasks = await db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .AsNoTracking()
            .ToListAsync();

        var payload = new
        {
            ExportedAt = DateTime.Now,
            Tasks = tasks.Select(t => new
            {
                t.Id,
                t.Title,
                t.Description,
                Type = t.Type.ToString(),
                Category = t.Category?.Name,
                Priority = t.Priority.ToString(),
                t.CreatedAt,
                t.StartDate,
                t.Deadline,
                t.Notes,
                t.IsArchived,
                Recurrence = t.Recurrence == null ? null : new
                {
                    Type = t.Recurrence.Type.ToString(),
                    t.Recurrence.Interval,
                    t.Recurrence.DaysOfWeek,
                    t.Recurrence.DayOfMonth,
                    t.Recurrence.EndDate
                },
                Instances = t.Instances.Select(i => new
                {
                    i.Id,
                    i.ScheduledDate,
                    Status = i.Status.ToString(),
                    i.CompletedAt
                }).OrderBy(i => i.ScheduledDate)
            })
        };

        var path = targetPath ?? Path.Combine(
            GetDefaultExportFolder(),
            $"taskdash-export-{DateTime.Now:yyyyMMdd-HHmmss}.json");

        var check = BackupPathValidator.ValidateExportFilePath(path, ".json");
        if (!check.Succeeded)
            throw new InvalidOperationException(check.Error ?? "Invalid export path.");

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, json, Encoding.UTF8);
        File.Move(tmp, path, overwrite: true);
        return path;
    }

    public async Task<string> ExportCsvAsync(string? targetPath = null)
    {
        await using var db = CreateDb();
        var instances = await db.TaskInstances
            .Include(i => i.Task)
                .ThenInclude(t => t!.Category)
            .AsNoTracking()
            .OrderBy(i => i.ScheduledDate)
            .ThenBy(i => i.Task.Title)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("ScheduledDate,Title,Type,Category,Priority,Status,CompletedAt,IsArchived,TaskId,InstanceId");

        foreach (var i in instances)
        {
            var t = i.Task;
            sb.Append(Csv(i.ScheduledDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))).Append(',');
            sb.Append(Csv(t.Title)).Append(',');
            sb.Append(Csv(t.Type.ToString())).Append(',');
            sb.Append(Csv(t.Category?.Name ?? "")).Append(',');
            sb.Append(Csv(t.Priority.ToString())).Append(',');
            sb.Append(Csv(i.Status.ToString())).Append(',');
            sb.Append(Csv(i.CompletedAt?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "")).Append(',');
            sb.Append(t.IsArchived ? "true" : "false").Append(',');
            sb.Append(t.Id).Append(',');
            sb.Append(i.Id);
            sb.AppendLine();
        }

        var path = targetPath ?? Path.Combine(
            GetDefaultExportFolder(),
            $"taskdash-instances-{DateTime.Now:yyyyMMdd-HHmmss}.csv");

        var check = BackupPathValidator.ValidateExportFilePath(path, ".csv");
        if (!check.Succeeded)
            throw new InvalidOperationException(check.Error ?? "Invalid export path.");

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, sb.ToString(), Encoding.UTF8);
        File.Move(tmp, path, overwrite: true);
        return path;
    }

    public Task<string> BackupDatabaseAsync(string? targetFolder = null)
    {
        var source = GetDatabasePath();
        if (!File.Exists(source))
            throw new FileNotFoundException("Database file not found.", source);

        var folder = targetFolder ?? GetDefaultExportFolder();
        Directory.CreateDirectory(folder);

        var dest = Path.Combine(folder, $"taskdash-backup-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        File.Copy(source, dest, overwrite: true);
        return Task.FromResult(dest);
    }

    private static string Csv(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}
