using Microsoft.EntityFrameworkCore;
using TaskDash.Infrastructure.Data;

namespace TaskDash.Tests.Helpers;

/// <summary>
/// Creates isolated SQLite (in-memory) or pure InMemory DbContexts for unit tests.
/// Each call produces a fresh database so tests never interfere with each other.
/// </summary>
public static class TestDbFactory
{
    /// <summary>
    /// SQLite in-memory database. Requires an open connection for the lifetime of the context.
    /// Preferred when you need real SQLite SQL behavior (unique indexes, etc.).
    /// </summary>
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
    /// Pure EF Core InMemory provider. Faster, but does not enforce all SQLite constraints.
    /// Good for pure service logic tests.
    /// </summary>
    public static TaskDashDbContext CreateInMemory(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<TaskDashDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .Options;

        var context = new TaskDashDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }
}
