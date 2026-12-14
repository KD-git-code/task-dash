using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Common;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public class BackupService : IBackupService
{
    private readonly IDbContextFactory<TaskDashDbContext> _dbFactory;
    private readonly ISettingsService _settings;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public BackupService(IDbContextFactory<TaskDashDbContext> dbFactory, ISettingsService settings)
    {
        _dbFactory = dbFactory;
        _settings = settings;
    }

    private TaskDashDbContext CreateDb() => _dbFactory.CreateDbContext();

    public string GetBackupFolder()
    {
        try
        {
            var s = _settings.GetAsync().GetAwaiter().GetResult();
            if (!string.IsNullOrWhiteSpace(s.CustomBackupFolder))
            {
                var check = BackupPathValidator.ValidateBackupFolder(s.CustomBackupFolder);
                if (check.Succeeded)
                    return s.CustomBackupFolder;
            }
        }
        catch { }

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TaskDash", "Backups");
        Directory.CreateDirectory(folder);
        return folder;
    }

    public async Task<string> CreateJsonBackupAsync(string? targetFolder = null, bool isAutomatic = false)
    {
        await using var db = CreateDb();
        var folder = targetFolder ?? GetBackupFolder();
        var folderCheck = BackupPathValidator.ValidateBackupFolder(folder);
        if (!folderCheck.Succeeded)
            throw new InvalidOperationException(folderCheck.Error ?? "Invalid backup folder.");

        Directory.CreateDirectory(folder);

        var prefix = isAutomatic ? "auto" : "manual";
        var path = Path.Combine(folder, $"taskdash-{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}.json");

        var categories = await db.Categories.AsNoTracking().ToListAsync();
        var tags = await db.Tags.AsNoTracking().ToListAsync();
        var tasks = await db.Tasks
            .Include(t => t.Category)
            .Include(t => t.Recurrence)
            .Include(t => t.Instances)
            .Include(t => t.TaskTags).ThenInclude(tt => tt.Tag)
            .Include(t => t.Reminders)
            .AsNoTracking()
            .ToListAsync();

        var payload = new BackupPayload
        {
            ExportedAt = DateTime.Now,
            FormatVersion = 2,
            Categories = categories.Select(c => new CategoryDto
            {
                Id = c.Id, Name = c.Name, Color = c.Color, SortOrder = c.SortOrder
            }).ToList(),
            Tags = tags.Select(t => new TagDto { Id = t.Id, Name = t.Name }).ToList(),
            Tasks = tasks.Select(t => new TaskDto
            {
                Id = t.Id,
                Title = t.Title,
                Description = t.Description,
                Type = t.Type.ToString(),
                CategoryId = t.CategoryId,
                CategoryName = t.Category?.Name,
                Priority = t.Priority.ToString(),
                CreatedAt = t.CreatedAt,
                StartDate = t.StartDate,
                Deadline = t.Deadline,
                Notes = t.Notes,
                IsArchived = t.IsArchived,
                EstimatedMinutes = t.EstimatedMinutes,
                Tags = t.TaskTags.Select(tt => tt.Tag.Name).ToList(),
                Recurrence = t.Recurrence == null ? null : new RecurrenceDto
                {
                    Type = t.Recurrence.Type.ToString(),
                    Interval = t.Recurrence.Interval,
                    DaysOfWeek = t.Recurrence.DaysOfWeek,
                    DayOfMonth = t.Recurrence.DayOfMonth,
                    MonthlyMode = t.Recurrence.MonthlyMode.ToString(),
                    Weekday = t.Recurrence.Weekday,
                    EndDate = t.Recurrence.EndDate,
                    MaxOccurrences = t.Recurrence.MaxOccurrences
                },
                Reminders = t.Reminders.Select(r => new ReminderDto
                {
                    OffsetBeforeDeadline = r.OffsetBeforeDeadline,
                    IsEnabled = r.IsEnabled
                }).ToList(),
                Instances = t.Instances.Select(i => new InstanceDto
                {
                    Id = i.Id,
                    ScheduledDate = i.ScheduledDate,
                    Status = i.Status.ToString(),
                    CompletedAt = i.CompletedAt,
                    Notes = i.Notes,
                    ActualMinutes = i.ActualMinutes
                }).OrderBy(i => i.ScheduledDate).ToList()
            }).ToList()
        };

        var json = JsonSerializer.Serialize(payload, JsonOpts);
        await WriteFileAtomicallyAsync(path, json);

        if (isAutomatic)
        {
            var s = await _settings.GetAsync();
            s.LastAutoBackupAt = DateTime.Now;
            await _settings.SaveAsync(s);
            PruneAutomaticBackups(s.AutoBackupRetainCount);
        }

        return path;
    }

    private static async Task WriteFileAtomicallyAsync(string targetPath, string content)
    {
        var tmpPath = targetPath + ".tmp";
        try
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            await using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await fs.WriteAsync(bytes);
                await fs.FlushAsync();
                fs.Flush(flushToDisk: true);
            }
            File.Move(tmpPath, targetPath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
            throw;
        }
    }

    public async Task<string?> RunAutoBackupIfDueAsync(TimeSpan? minInterval = null)
    {
        var s = await _settings.GetAsync();
        if (!s.AutoBackupEnabled) return null;

        var interval = minInterval ?? TimeSpan.FromHours(24);
        if (s.LastAutoBackupAt.HasValue && DateTime.Now - s.LastAutoBackupAt.Value < interval)
            return null;

        return await CreateJsonBackupAsync(isAutomatic: true);
    }

    public void PruneAutomaticBackups(int retainCount = 3)
    {
        retainCount = Math.Clamp(retainCount, 1, 20);
        var folder = GetBackupFolder();
        if (!Directory.Exists(folder)) return;

        var autos = Directory.GetFiles(folder, "taskdash-auto-*.json")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.CreationTimeUtc)
            .ToList();

        foreach (var old in autos.Skip(retainCount))
        {
            try { old.Delete(); } catch { /* ignore locked files */ }
        }
    }

    public IReadOnlyList<string> ListAutomaticBackups()
    {
        var folder = GetBackupFolder();
        if (!Directory.Exists(folder)) return Array.Empty<string>();
        return Directory.GetFiles(folder, "taskdash-auto-*.json")
            .OrderByDescending(f => f)
            .ToList();
    }

    public async Task<ImportResult> ImportJsonAsync(string filePath, bool merge = true)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("Backup file not found.", filePath);

        const long maxBackupBytes = 50L * 1024 * 1024;
        var info = new FileInfo(filePath);
        if (info.Length == 0)
            throw new InvalidOperationException("Backup file is empty.");
        if (info.Length > maxBackupBytes)
            throw new InvalidOperationException("Backup file exceeds the 50 MB safety limit.");

        var json = await File.ReadAllTextAsync(filePath, Encoding.UTF8);

        // Structural JSON pre-validation before touching the database
        BackupPayload payload;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("Invalid backup format: root must be a JSON object.");

            var hasTasksProp = doc.RootElement.EnumerateObject()
                .Any(p => string.Equals(p.Name, "tasks", StringComparison.OrdinalIgnoreCase));
            if (!hasTasksProp)
                throw new InvalidOperationException("Invalid backup format: missing 'Tasks' collection.");

            payload = JsonSerializer.Deserialize<BackupPayload>(json, JsonOpts)
                      ?? throw new InvalidOperationException("Could not parse backup JSON.");
        }
        catch (JsonException jex)
        {
            throw new InvalidOperationException($"Malformed JSON backup: {jex.Message}", jex);
        }

        if (payload.FormatVersion is < 1 or > 2)
            throw new InvalidOperationException($"Unsupported backup format version: {payload.FormatVersion}.");
        if (payload.Tasks == null)
            throw new InvalidOperationException("Backup contains no tasks array.");

        await using var db = CreateDb();
        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
        var result = new ImportResult();

        // Categories by name
        var existingCats = await db.Categories.ToListAsync();
        var catByName = existingCats.ToDictionary(c => c.Name, c => c, StringComparer.OrdinalIgnoreCase);

        foreach (var c in payload.Categories ?? new())
        {
            if (string.IsNullOrWhiteSpace(c.Name)) continue;
            if (catByName.ContainsKey(c.Name)) continue;
            var entity = new Category
            {
                Id = c.Id == Guid.Empty ? Guid.NewGuid() : c.Id,
                Name = c.Name,
                Color = c.Color,
                SortOrder = c.SortOrder
            };
            // Avoid PK clash
            if (await db.Categories.AnyAsync(x => x.Id == entity.Id))
                entity.Id = Guid.NewGuid();
            db.Categories.Add(entity);
            catByName[c.Name] = entity;
            result.CategoriesImported++;
        }
        await db.SaveChangesAsync();

        // Tags
        var existingTags = await db.Tags.ToListAsync();
        var tagByName = existingTags.ToDictionary(t => t.Name, t => t, StringComparer.OrdinalIgnoreCase);
        foreach (var t in payload.Tags ?? new())
        {
            if (string.IsNullOrWhiteSpace(t.Name) || tagByName.ContainsKey(t.Name)) continue;
            var entity = new Tag { Id = Guid.NewGuid(), Name = t.Name };
            db.Tags.Add(entity);
            tagByName[t.Name] = entity;
        }
        await db.SaveChangesAsync();

        foreach (var td in payload.Tasks ?? new())
        {
            if (string.IsNullOrWhiteSpace(td.Title)) continue;

            TaskItem? task = null;
            if (merge && td.Id != Guid.Empty)
                task = await db.Tasks.Include(t => t.Recurrence).Include(t => t.Instances)
                    .FirstOrDefaultAsync(t => t.Id == td.Id);

            var isNew = task == null;
            if (isNew)
            {
                task = new TaskItem { Id = td.Id == Guid.Empty ? Guid.NewGuid() : td.Id };
                if (await db.Tasks.AnyAsync(t => t.Id == task.Id))
                    task.Id = Guid.NewGuid();
                db.Tasks.Add(task);
                result.TasksImported++;
            }

            task!.Title = td.Title;
            task.Description = td.Description;
            task.Type = Enum.TryParse<TaskType>(td.Type, true, out var ty) ? ty : TaskType.OneTime;
            task.Priority = Enum.TryParse<Priority>(td.Priority, true, out var pr) ? pr : Priority.Normal;
            task.CreatedAt = td.CreatedAt == default ? DateTime.Now : td.CreatedAt;
            task.StartDate = td.StartDate;
            task.Deadline = td.Deadline;
            task.Notes = td.Notes;
            task.IsArchived = td.IsArchived;
            task.EstimatedMinutes = td.EstimatedMinutes;

            if (td.CategoryId.HasValue && await db.Categories.AnyAsync(c => c.Id == td.CategoryId))
                task.CategoryId = td.CategoryId;
            else if (!string.IsNullOrWhiteSpace(td.CategoryName) && catByName.TryGetValue(td.CategoryName, out var cat))
                task.CategoryId = cat.Id;

            if (td.Recurrence != null && task.Type == TaskType.CustomRecurring)
            {
                task.Recurrence ??= new RecurrenceRule { TaskId = task.Id };
                task.Recurrence.Type = Enum.TryParse<RecurrenceType>(td.Recurrence.Type, true, out var rt) ? rt : RecurrenceType.Weekly;
                task.Recurrence.Interval = Math.Max(1, td.Recurrence.Interval);
                task.Recurrence.DaysOfWeek = td.Recurrence.DaysOfWeek;
                task.Recurrence.DayOfMonth = td.Recurrence.DayOfMonth;
                task.Recurrence.MonthlyMode = Enum.TryParse<MonthlyRecurrenceMode>(td.Recurrence.MonthlyMode, true, out var mm)
                    ? mm : MonthlyRecurrenceMode.DayOfMonth;
                task.Recurrence.Weekday = td.Recurrence.Weekday;
                task.Recurrence.EndDate = td.Recurrence.EndDate;
                task.Recurrence.MaxOccurrences = td.Recurrence.MaxOccurrences;
            }

            await db.SaveChangesAsync();

            // Tags
            if (td.Tags != null)
            {
                var existingLinks = await db.TaskTags.Where(tt => tt.TaskId == task.Id).ToListAsync();
                db.TaskTags.RemoveRange(existingLinks);
                foreach (var name in td.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!tagByName.TryGetValue(name, out var tag))
                    {
                        tag = new Tag { Id = Guid.NewGuid(), Name = name };
                        db.Tags.Add(tag);
                        tagByName[name] = tag;
                        await db.SaveChangesAsync();
                    }
                    db.TaskTags.Add(new TaskTag { TaskId = task.Id, TagId = tag.Id });
                }
                await db.SaveChangesAsync();
            }

            // Instances — merge by scheduled date
            foreach (var idto in td.Instances ?? new())
            {
                var day = idto.ScheduledDate.Date;
                var inst = await db.TaskInstances
                    .FirstOrDefaultAsync(i => i.TaskId == task.Id && i.ScheduledDate.Date == day);
                if (inst == null)
                {
                    inst = new TaskInstance
                    {
                        Id = idto.Id == Guid.Empty ? Guid.NewGuid() : idto.Id,
                        TaskId = task.Id,
                        ScheduledDate = day
                    };
                    if (await db.TaskInstances.AnyAsync(i => i.Id == inst.Id))
                        inst.Id = Guid.NewGuid();
                    db.TaskInstances.Add(inst);
                    result.InstancesImported++;
                }
                inst.Status = Enum.TryParse<CompletionStatus>(idto.Status, true, out var st)
                    ? st : CompletionStatus.Pending;
                inst.CompletedAt = idto.CompletedAt;
                inst.Notes = idto.Notes;
                inst.ActualMinutes = idto.ActualMinutes;
            }
            await db.SaveChangesAsync();
        }

        await tx.CommitAsync();
        result.Message = $"Imported {result.TasksImported} tasks, {result.InstancesImported} instances, {result.CategoriesImported} categories.";
        return result;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    // ---- DTOs ----
    private class BackupPayload
    {
        public DateTime ExportedAt { get; set; }
        public int FormatVersion { get; set; } = 2;
        public List<CategoryDto>? Categories { get; set; }
        public List<TagDto>? Tags { get; set; }
        public List<TaskDto>? Tasks { get; set; }
    }
    private class CategoryDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string? Color { get; set; }
        public int SortOrder { get; set; }
    }
    private class TagDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
    }
    private class TaskDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = "";
        public string? Description { get; set; }
        public string Type { get; set; } = "OneTime";
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public string Priority { get; set; } = "Normal";
        public DateTime CreatedAt { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? Deadline { get; set; }
        public string? Notes { get; set; }
        public bool IsArchived { get; set; }
        public int? EstimatedMinutes { get; set; }
        public List<string>? Tags { get; set; }
        public RecurrenceDto? Recurrence { get; set; }
        public List<ReminderDto>? Reminders { get; set; }
        public List<InstanceDto>? Instances { get; set; }
    }
    private class RecurrenceDto
    {
        public string Type { get; set; } = "Daily";
        public int Interval { get; set; } = 1;
        public string? DaysOfWeek { get; set; }
        public int? DayOfMonth { get; set; }
        public string? MonthlyMode { get; set; }
        public int? Weekday { get; set; }
        public DateTime? EndDate { get; set; }
        public int? MaxOccurrences { get; set; }
    }
    private class ReminderDto
    {
        public TimeSpan OffsetBeforeDeadline { get; set; }
        public bool IsEnabled { get; set; } = true;
    }
    private class InstanceDto
    {
        public Guid Id { get; set; }
        public DateTime ScheduledDate { get; set; }
        public string Status { get; set; } = "Pending";
        public DateTime? CompletedAt { get; set; }
        public string? Notes { get; set; }
        public int? ActualMinutes { get; set; }
    }
}
