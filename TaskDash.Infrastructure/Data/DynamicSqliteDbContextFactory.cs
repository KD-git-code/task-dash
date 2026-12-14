using System.Runtime.Versioning;
using Microsoft.EntityFrameworkCore;
using TaskDash.Infrastructure.Security;

namespace TaskDash.Infrastructure.Data;

/// <summary>
/// Builds a fresh DbContextOptions on each CreateDbContext so toggling SQLCipher at-rest
/// encryption in Settings takes effect immediately without requiring an app restart.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DynamicSqliteDbContextFactory : IDbContextFactory<TaskDashDbContext>
{
    private readonly string _dbPath;
    private readonly string _appDataDir;

    public DynamicSqliteDbContextFactory(string dbPath, string appDataDir)
    {
        _dbPath = dbPath;
        _appDataDir = appDataDir;
    }

    public TaskDashDbContext CreateDbContext()
    {
        var connStr = DatabaseEncryptionManager.BuildConnectionString(_dbPath, _appDataDir);
        var builder = new DbContextOptionsBuilder<TaskDashDbContext>();
        builder.UseSqlite(connStr);
        return new TaskDashDbContext(builder.Options);
    }
}
