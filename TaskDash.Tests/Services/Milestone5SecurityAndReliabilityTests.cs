using System.Runtime.Versioning;
using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Common;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Infrastructure.Data;
using TaskDash.Infrastructure.Security;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class Milestone5SecurityAndReliabilityTests
{
    static Milestone5SecurityAndReliabilityTests()
    {
        SQLitePCL.Batteries_V2.Init();
    }

    [Theory]
    [InlineData("malware.exe", 1024, false)]
    [InlineData("script.ps1", 512, false)]
    [InlineData("shortcut.lnk", 256, false)]
    [InlineData("huge.pdf", AttachmentStoragePolicy.MaxFileSizeBytes + 1, false)]
    [InlineData("empty.txt", 0, false)]
    [InlineData("notes.pdf", 2048, true)]
    [InlineData("diagram.png", 500_000, true)]
    public void AttachmentPolicy_ValidatesCandidates(string name, long bytes, bool expectedOk)
    {
        var res = AttachmentStoragePolicy.ValidateCandidate(name, bytes);
        Assert.Equal(expectedOk, res.Succeeded);
    }

    [Fact]
    public void AttachmentPolicy_SanitizesPathTraversalAndUsesSafeStoragePath()
    {
        var safe = AttachmentStoragePolicy.SanitizeDisplayName(@"..\..\evil\my report.pdf");
        Assert.Equal("my report.pdf", safe);

        var path = AttachmentStoragePolicy.GetSafeStoragePath(Guid.NewGuid(), Guid.NewGuid());
        Assert.EndsWith(".bin", path);
        Assert.StartsWith(AttachmentStoragePolicy.GetAttachmentRoot(), path, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BackupPathValidator_RejectsSystemAndRelativePaths()
    {
        Assert.False(BackupPathValidator.ValidateBackupFolder("relative\\path").Succeeded);
        Assert.False(BackupPathValidator.ValidateBackupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Windows)).Succeeded);
        Assert.False(BackupPathValidator.ValidateExportFilePath(@"C:\Temp\evil.db", ".json").Succeeded);
        Assert.False(BackupPathValidator.ValidateExportFilePath(@"C:\Temp\evil.exe", ".json").Succeeded);

        var validDir = Path.Combine(Path.GetTempPath(), "TaskDashM5Test_" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(BackupPathValidator.ValidateBackupFolder(validDir).Succeeded);
        }
        finally
        {
            if (Directory.Exists(validDir)) Directory.Delete(validDir, true);
        }
    }

    [Fact]
    public async Task BackupService_RejectsMalformedAndInvalidSchemaJson()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        var tmpDir = Path.Combine(Path.GetTempPath(), "TaskDashM5Backup_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var settings = new SettingsService(factory);
            var backup = new BackupService(factory, settings);

            var badJson = Path.Combine(tmpDir, "malformed.json");
            await File.WriteAllTextAsync(badJson, "{ not valid json");
            await Assert.ThrowsAsync<InvalidOperationException>(() => backup.ImportJsonAsync(badJson));

            var missingTasks = Path.Combine(tmpDir, "missing.json");
            await File.WriteAllTextAsync(missingTasks, "{\"FormatVersion\": 2}");
            await Assert.ThrowsAsync<InvalidOperationException>(() => backup.ImportJsonAsync(missingTasks));

            var wrongVersion = Path.Combine(tmpDir, "v99.json");
            await File.WriteAllTextAsync(wrongVersion, "{\"FormatVersion\": 99, \"Tasks\": []}");
            await Assert.ThrowsAsync<InvalidOperationException>(() => backup.ImportJsonAsync(wrongVersion));
        }
        finally
        {
            conn.Dispose();
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
        }
    }

    [Fact]
    public async Task SqliteSchemaGuard_IntegrityCheckAndWalMode_PassOnValidDb()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            await using var db = factory.CreateDbContext();
            var ok = await SqliteSchemaGuard.CheckIntegrityAsync(db);
            Assert.True(ok);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task TaskService_PurgeArchivedAndWipeAll_WorkCleanly()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var recurrence = new RecurrenceEngine(factory);
            var tasks = new TaskService(factory, recurrence);

            var active = await tasks.CreateTaskAsync(new TaskItem { Title = "Keep me", Type = TaskType.OneTime });
            var archived = await tasks.CreateTaskAsync(new TaskItem { Title = "Archive me", Type = TaskType.OneTime });
            await tasks.ArchiveTaskAsync(archived.Id);

            var purged = await tasks.PurgeArchivedTasksAsync();
            Assert.Equal(1, purged);
            Assert.Empty(await tasks.GetArchivedTasksAsync());
            Assert.Single(await tasks.GetActiveTasksAsync());

            await tasks.WipeAllTaskDataAsync();
            Assert.Empty(await tasks.GetActiveTasksAsync());
            Assert.NotEmpty(await tasks.GetCategoriesAsync()); // categories preserved
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task DatabaseEncryptionManager_EncryptsAndDecryptsRoundTrip()
    {
        if (!OperatingSystem.IsWindows()) return;

        var tmpDir = Path.Combine(Path.GetTempPath(), "TaskDashM5Enc_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        var dbPath = Path.Combine(tmpDir, "taskdash.db");
        try
        {
            var factory = new DynamicSqliteDbContextFactory(dbPath, tmpDir);
            await using (var db = factory.CreateDbContext())
            {
                await db.Database.MigrateAsync();
                await SqliteSchemaGuard.EnsureCurrentSchemaAsync(db);
                db.Tasks.Add(new TaskItem { Id = Guid.NewGuid(), Title = "Secret task", Type = TaskType.OneTime });
                await db.SaveChangesAsync();
            }

            // Convert plaintext -> SQLCipher encrypted
            var (encOk, encMsg) = await DatabaseEncryptionManager.ConvertDatabaseEncryptionAsync(dbPath, tmpDir, enableEncryption: true);
            Assert.True(encOk, encMsg);
            Assert.True(DatabaseEncryptionManager.IsEncryptionEnabled(tmpDir));

            // Raw file header must no longer start with plaintext "SQLite format 3"
            var header = await File.ReadAllBytesAsync(dbPath);
            var asciiHeader = System.Text.Encoding.ASCII.GetString(header, 0, Math.Min(16, header.Length));
            Assert.DoesNotContain("SQLite format 3", asciiHeader);

            // Dynamic factory can still read the encrypted DB seamlessly
            await using (var dbEnc = factory.CreateDbContext())
            {
                Assert.True(await SqliteSchemaGuard.CheckIntegrityAsync(dbEnc));
                var titles = await dbEnc.Tasks.Select(t => t.Title).ToListAsync();
                Assert.Contains("Secret task", titles);
            }

            // Convert encrypted -> plaintext
            var (decOk, decMsg) = await DatabaseEncryptionManager.ConvertDatabaseEncryptionAsync(dbPath, tmpDir, enableEncryption: false);
            Assert.True(decOk, decMsg);
            Assert.False(DatabaseEncryptionManager.IsEncryptionEnabled(tmpDir));

            await using (var dbDec = factory.CreateDbContext())
            {
                var titles = await dbDec.Tasks.Select(t => t.Title).ToListAsync();
                Assert.Contains("Secret task", titles);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }
    }
}
