using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Domain.Themes;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Schema / settings / cross-cutting invariants.
/// </summary>
public class SchemaAndSettingsTests
{
    [Fact]
    public async Task EnsureCreated_HasTasksCategoriesInstancesAppSettings()
    {
        var (ctx, conn) = TestDbFactory.CreateSqliteInMemory();
        try
        {
            // EnsureCreated runs in factory
            Assert.True(await ctx.Categories.AnyAsync());
            Assert.NotNull(ctx.Model.FindEntityType(typeof(TaskItem)));
            Assert.NotNull(ctx.Model.FindEntityType(typeof(TaskInstance)));
            Assert.NotNull(ctx.Model.FindEntityType(typeof(AppSettings)));
            Assert.NotNull(ctx.Model.FindEntityType(typeof(Category)));

            // ThemeId property is on the model
            var settingsEntity = ctx.Model.FindEntityType(typeof(AppSettings));
            Assert.NotNull(settingsEntity!.FindProperty(nameof(AppSettings.ThemeId)));
            Assert.NotNull(settingsEntity.FindProperty(nameof(AppSettings.NotificationsEnabled)));

            // Task estimated duration column
            var taskEntity = ctx.Model.FindEntityType(typeof(TaskItem));
            Assert.NotNull(taskEntity!.FindProperty(nameof(TaskItem.EstimatedMinutes)));
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public async Task Settings_ThemeId_RoundTrips()
    {
        var (ctx, conn) = TestDbFactory.CreateSqliteInMemory();
        try
        {
            var svc = new SettingsService(ctx);
            var s = await svc.GetAsync();
            Assert.False(string.IsNullOrWhiteSpace(s.ThemeId));

            s.ThemeId = "ocean-depth";
            await svc.SaveAsync(s);

            ctx.ChangeTracker.Clear();
            var again = await svc.GetAsync();
            Assert.Equal("ocean-depth", again.ThemeId);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }

    [Fact]
    public void ThemeCatalog_IdsAreStableAndHexValid()
    {
        Assert.True(ThemeCatalog.All.Count >= 7);
        foreach (var t in ThemeCatalog.All)
        {
            Assert.StartsWith("#", t.BaseHex);
            Assert.Equal(7, t.BaseHex.Length);
            Assert.NotNull(ThemeCatalog.Get(t.Id));
        }
        Assert.Equal("midnight-indigo", ThemeCatalog.DefaultId);
    }

    [Fact]
    public async Task TaskItem_EstimatedMinutes_ColumnExistsAndPersists()
    {
        var (ctx, conn) = TestDbFactory.CreateSqliteInMemory();
        try
        {
            var prop = ctx.Model.FindEntityType(typeof(TaskItem))!.FindProperty(nameof(TaskItem.EstimatedMinutes));
            Assert.NotNull(prop);

            var engine = new RecurrenceEngine(ctx);
            var svc = new TaskService(ctx, engine);
            var t = await svc.CreateTaskAsync(new TaskItem
            {
                Title = "Timed",
                Type = TaskType.OneTime,
                EstimatedMinutes = 90
            });

            ctx.ChangeTracker.Clear();
            var loaded = await svc.GetTaskByIdAsync(t.Id);
            Assert.Equal(90, loaded!.EstimatedMinutes);
        }
        finally
        {
            conn.Dispose();
            ctx.Dispose();
        }
    }
}
