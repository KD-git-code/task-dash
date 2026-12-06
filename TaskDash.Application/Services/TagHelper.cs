using Microsoft.EntityFrameworkCore;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Application.Services;

public static class TagHelper
{
    public static async Task SetTagsAsync(TaskDashDbContext db, TaskItem task, string? tagsText)
    {
        var existingLinks = await db.TaskTags.Where(tt => tt.TaskId == task.Id).ToListAsync();
        if (existingLinks.Count > 0)
        {
            db.TaskTags.RemoveRange(existingLinks);
            await db.SaveChangesAsync();
        }

        if (string.IsNullOrWhiteSpace(tagsText))
            return;

        var names = tagsText
            .Split(new[] { ',', ' ', '#' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(n => n.Trim().TrimStart('#'))
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var name in names)
        {
            var tag = await db.Tags.FirstOrDefaultAsync(t => t.Name.ToLower() == name.ToLower());
            if (tag == null)
            {
                tag = new Tag { Name = name };
                db.Tags.Add(tag);
                await db.SaveChangesAsync();
            }

            db.TaskTags.Add(new TaskTag { TaskId = task.Id, TagId = tag.Id });
        }

        await db.SaveChangesAsync();
    }

    public static async Task<string> GetTagsTextAsync(TaskDashDbContext db, Guid taskId)
    {
        var names = await db.TaskTags
            .Where(tt => tt.TaskId == taskId)
            .Include(tt => tt.Tag)
            .Select(tt => tt.Tag.Name)
            .ToListAsync();
        return string.Join(", ", names);
    }
}
