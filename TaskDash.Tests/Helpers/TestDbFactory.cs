using Microsoft.EntityFrameworkCore;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Tests.Helpers;

/// <summary>
/// Creates isolated SQLite (in-memory) or pure InMemory DbContexts / factories for unit tests.
/// </summary>
public static class TestDbFactory
{
    public static (TaskDashDbContext Context, Microsoft.Data.Sqlite.SqliteConnection Connection) CreateSqliteInMemory()
    {
        var connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<TaskDashDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new TaskDashDbContext(options);
        context.Database.EnsureCreated();
        return (context, connection);
    }

    /// <summary>
    /// Factory that always creates a context on the same open in-memory connection.
    /// </summary>
    public static (IDbContextFactory<TaskDashDbContext> Factory, Microsoft.Data.Sqlite.SqliteConnection Connection)
        CreateSqliteFactory()
    {
        var connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<TaskDashDbContext>()
            .UseSqlite(connection)
            .Options;

        using (var bootstrap = new TaskDashDbContext(options))
            bootstrap.Database.EnsureCreated();

        return (new TestContextFactory(options), connection);
    }

    public static TaskDashDbContext CreateInMemory(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<TaskDashDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .Options;

        var context = new TaskDashDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private sealed class TestContextFactory : IDbContextFactory<TaskDashDbContext>
    {
        private readonly DbContextOptions<TaskDashDbContext> _options;
        public TestContextFactory(DbContextOptions<TaskDashDbContext> options) => _options = options;
        public TaskDashDbContext CreateDbContext() => new(_options);
    }
}
