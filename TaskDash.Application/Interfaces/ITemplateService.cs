using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TaskDash.Domain.Entities;

namespace TaskDash.Application.Interfaces;

public sealed class TaskTemplateItem
{
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public TaskType Type { get; set; } = TaskType.OneTime;
    public Priority Priority { get; set; } = Priority.Normal;
    public int? EstimatedMinutes { get; set; }
    public string? CategoryName { get; set; }
    public string? TagsText { get; set; }
}

public sealed class RoutinePack
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsBuiltIn { get; set; }
    public List<TaskTemplateItem> Items { get; set; } = new();
}

public interface ITemplateService
{
    IReadOnlyList<RoutinePack> GetAllPacks();
    Task SaveCustomPackAsync(RoutinePack pack);
    Task<bool> DeleteCustomPackAsync(string id);
    Task<int> InstantiatePackAsync(string packId, DateTime? targetDate = null);
}
