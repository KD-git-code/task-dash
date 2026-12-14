using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Models;
using TaskDash.Domain.Entities;

namespace TaskDash.Application.Services;

public sealed class TemplateService : ITemplateService
{
    private readonly ITaskService _tasks;
    private readonly string _storagePath;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly List<RoutinePack> _builtInPacks = new()
    {
        new RoutinePack
        {
            Id = "builtin-morning-routine",
            Name = "Morning Routine",
            Description = "Start your day right with essential daily habits and planning.",
            IsBuiltIn = true,
            Items = new List<TaskTemplateItem>
            {
                new TaskTemplateItem { Title = "Review daily schedule and top priorities", Notes = "Check calendar and active tasks.", Type = TaskType.Daily, Priority = Priority.High, EstimatedMinutes = 10, CategoryName = "Personal" },
                new TaskTemplateItem { Title = "Light stretching or exercise", Notes = "15 minutes of movement.", Type = TaskType.Daily, Priority = Priority.Normal, EstimatedMinutes = 15, CategoryName = "Health" },
                new TaskTemplateItem { Title = "Hydrate and healthy breakfast", Notes = "Drink 500ml water.", Type = TaskType.Daily, Priority = Priority.Normal, EstimatedMinutes = 20, CategoryName = "Health" }
            }
        },
        new RoutinePack
        {
            Id = "builtin-deep-work-sprint",
            Name = "Deep Work Sprint",
            Description = "High-focus sessions for tackling your hardest projects.",
            IsBuiltIn = true,
            Items = new List<TaskTemplateItem>
            {
                new TaskTemplateItem { Title = "Deep Work Block 1", Notes = "No notifications, single-tasking.", Type = TaskType.OneTime, Priority = Priority.Critical, EstimatedMinutes = 45, CategoryName = "Work" },
                new TaskTemplateItem { Title = "Deep Work Block 2", Notes = "Follow-up execution.", Type = TaskType.OneTime, Priority = Priority.High, EstimatedMinutes = 25, CategoryName = "Work" }
            }
        },
        new RoutinePack
        {
            Id = "builtin-weekly-review",
            Name = "Weekly Review",
            Description = "Reflect on accomplishments and plan the week ahead.",
            IsBuiltIn = true,
            Items = new List<TaskTemplateItem>
            {
                new TaskTemplateItem { Title = "Clear inbox and organize completed items", Notes = "Archive finished tasks and review logs.", Type = TaskType.OneTime, Priority = Priority.Normal, EstimatedMinutes = 20, CategoryName = "Admin" },
                new TaskTemplateItem { Title = "Review overdue tasks and reschedule", Notes = "Clean up past-due items.", Type = TaskType.OneTime, Priority = Priority.High, EstimatedMinutes = 15, CategoryName = "Admin" },
                new TaskTemplateItem { Title = "Set goals for next week", Notes = "Define top 3 rocks.", Type = TaskType.OneTime, Priority = Priority.Critical, EstimatedMinutes = 30, CategoryName = "Admin" }
            }
        }
    };

    public TemplateService(ITaskService tasks)
    {
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(localAppData, "TaskDash");
        Directory.CreateDirectory(dir);
        _storagePath = Path.Combine(dir, "templates.json");
    }

    public IReadOnlyList<RoutinePack> GetAllPacks()
    {
        var allPacks = new List<RoutinePack>(_builtInPacks);
        var customPacks = LoadCustomPacks();
        allPacks.AddRange(customPacks);
        return allPacks;
    }

    public async Task SaveCustomPackAsync(RoutinePack pack)
    {
        if (pack == null) throw new ArgumentNullException(nameof(pack));
        if (string.IsNullOrEmpty(pack.Id))
        {
            pack.Id = "custom-" + Guid.NewGuid().ToString("N");
        }
        pack.IsBuiltIn = false;

        var customPacks = LoadCustomPacks();
        var existingIdx = customPacks.FindIndex(p => p.Id == pack.Id);
        if (existingIdx >= 0)
        {
            customPacks[existingIdx] = pack;
        }
        else
        {
            customPacks.Add(pack);
        }

        await WriteCustomPacksAsync(customPacks);
    }

    public async Task<bool> DeleteCustomPackAsync(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        var customPacks = LoadCustomPacks();
        int removed = customPacks.RemoveAll(p => p.Id == id);
        if (removed > 0)
        {
            await WriteCustomPacksAsync(customPacks);
            return true;
        }
        return false;
    }

    public async Task<int> InstantiatePackAsync(string packId, DateTime? targetDate = null)
    {
        var allPacks = GetAllPacks();
        var pack = allPacks.FirstOrDefault(p => p.Id == packId);
        if (pack == null) return 0;

        var categories = await _tasks.GetCategoriesAsync();
        var catDict = categories.ToDictionary(c => c.Name, c => c.Id, StringComparer.OrdinalIgnoreCase);

        int createdCount = 0;
        var tDate = targetDate ?? DateTime.Today;

        foreach (var item in pack.Items)
        {
            Guid? catId = null;
            if (!string.IsNullOrEmpty(item.CategoryName) && catDict.TryGetValue(item.CategoryName, out var foundCatId))
            {
                catId = foundCatId;
            }

            var request = new TaskWriteRequest
            {
                Title = item.Title,
                Notes = item.Notes,
                Type = item.Type,
                Priority = item.Priority,
                EstimatedMinutes = item.EstimatedMinutes,
                CategoryId = catId,
                TagsText = item.TagsText,
                StartDate = item.Type == TaskType.OneTime ? tDate : null,
                Deadline = item.Type == TaskType.OneTime ? tDate.AddHours(21) : null
            };

            var res = await _tasks.CreateFromWriteAsync(request);
            if (res.Succeeded)
            {
                createdCount++;
            }
        }

        return createdCount;
    }

    private List<RoutinePack> LoadCustomPacks()
    {
        try
        {
            if (!File.Exists(_storagePath)) return new List<RoutinePack>();
            string json = File.ReadAllText(_storagePath);
            return JsonSerializer.Deserialize<List<RoutinePack>>(json) ?? new List<RoutinePack>();
        }
        catch
        {
            return new List<RoutinePack>();
        }
    }

    private async Task WriteCustomPacksAsync(List<RoutinePack> packs)
    {
        string json = JsonSerializer.Serialize(packs, JsonOpts);
        string tempPath = _storagePath + ".tmp";
        await File.WriteAllTextAsync(tempPath, json);
        if (File.Exists(_storagePath))
        {
            File.Delete(_storagePath);
        }
        File.Move(tempPath, _storagePath);
    }
}
