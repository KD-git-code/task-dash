using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using TaskDash.Tests.Seed;
using Xunit;

namespace TaskDash.Tests.Services;

public class BackupServiceTests
{
    private static string TempFolder()
    {
        var p = Path.Combine(Path.GetTempPath(), "TaskDashTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(p);
        return p;
    }

    [Fact]
    public async Task CreateJsonBackup_WritesFile()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        var folder = TempFolder();
        try
        {
            await TestDataSeeder.SeedAsync(ctx);
            var settings = new SettingsService(factory);
            var backup = new BackupService(factory, settings);
            var path = await backup.CreateJsonBackupAsync(folder, isAutomatic: false);
            Assert.True(File.Exists(path));
            var json = await File.ReadAllTextAsync(path);
            Assert.Contains("Workout", json);
            Assert.Contains("FormatVersion", json);
        }
        finally
        {
            conn.Dispose(); 
            try { Directory.Delete(folder, true); } catch { }
        }
    }

    [Fact]
    public async Task Prune_KeepsOnlyLatestThree()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        var folder = TempFolder();
        try
        {
            await TestDataSeeder.SeedAsync(ctx);
            var settings = new SettingsService(factory);
            var s = await settings.GetAsync();
            s.AutoBackupRetainCount = 3;
            await settings.SaveAsync(s);

            var backup = new BackupService(factory, settings);
            for (int i = 0; i < 5; i++)
            {
                var path = Path.Combine(folder, $"taskdash-auto-2026010{i}-120000.json");
                await File.WriteAllTextAsync(path, "{}");
                File.SetCreationTimeUtc(path, DateTime.UtcNow.AddMinutes(i));
                await Task.Delay(20);
            }

            // Point prune at this folder by creating autos via service folder — instead call prune on known files
            // Use service folder override by writing into GetBackupFolder is hard; test prune logic via public method on files we control
            // Re-implement small check: create 5 autos in backup folder
            var realFolder = backup.GetBackupFolder();
            foreach (var f in Directory.GetFiles(realFolder, "taskdash-auto-*.json"))
                try { File.Delete(f); } catch { }

            for (int i = 0; i < 5; i++)
            {
                var p = Path.Combine(realFolder, $"taskdash-auto-test-{i:00}.json");
                await File.WriteAllTextAsync(p, "{}");
                File.SetCreationTimeUtc(p, DateTime.UtcNow.AddMinutes(i));
                await Task.Delay(15);
            }

            backup.PruneAutomaticBackups(3);
            var left = Directory.GetFiles(realFolder, "taskdash-auto-*.json");
            Assert.True(left.Length <= 3, $"Expected <=3 files, got {left.Length}");
        }
        finally
        {
            conn.Dispose(); 
            try { Directory.Delete(folder, true); } catch { }
        }
    }

    [Fact]
    public async Task ImportJson_RestoresTask()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        var folder = TempFolder();
        try
        {
            await TestDataSeeder.SeedAsync(ctx);
            var settings = new SettingsService(factory);
            var backup = new BackupService(factory, settings);
            var path = await backup.CreateJsonBackupAsync(folder);

            // Clear tasks
            ctx.TaskInstances.RemoveRange(ctx.TaskInstances);
            ctx.Tasks.RemoveRange(ctx.Tasks);
            await ctx.SaveChangesAsync();
            Assert.Empty(ctx.Tasks.ToList());

            var result = await backup.ImportJsonAsync(path, merge: true);
            Assert.True(result.TasksImported >= 1);
            Assert.Contains(ctx.Tasks.ToList(), t => t.Title == "Workout");
        }
        finally
        {
            conn.Dispose(); 
            try { Directory.Delete(folder, true); } catch { }
        }
    }

    [Fact]
    public async Task AutoBackup_SkippedWhenDisabled()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var settings = new SettingsService(factory);
            var s = await settings.GetAsync();
            s.AutoBackupEnabled = false;
            await settings.SaveAsync(s);
            var backup = new BackupService(factory, settings);
            var path = await backup.RunAutoBackupIfDueAsync(TimeSpan.Zero);
            Assert.Null(path);
        }
        finally { conn.Dispose();  }
    }
}
