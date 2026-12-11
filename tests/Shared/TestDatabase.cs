using GeDeals.Core.Config;
using GeDeals.Core.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GeDeals.TestSupport;

/// <summary>
/// A migrated, empty PostgreSQL database named ge_deals_test_*, dropped on dispose.
/// Use as IClassFixture&lt;TestDatabase&gt;. The ge_deals database is never touched.
/// </summary>
public sealed class TestDatabase : IAsyncLifetime
{
    public string Name { get; } = "ge_deals_test_" + Guid.NewGuid().ToString("N");
    public string ConnectionString { get; }

    // Dropping a database waits for a checkpoint, which can take more than the normal 30 s while all test projects start.
    public TestDatabase() =>
        ConnectionString = Guard(new NpgsqlConnectionStringBuilder(ProjectPaths.ConnectionString()) { Database = Name, CommandTimeout = 180 }.ConnectionString);

    public const string Prefix = "ge_deals_test_";

    /// <summary>
    /// Tests share the PostgreSQL server of the live app and only swap the name of the database (docs/PLAN_0.13.md, section 11.4, test 6): a connection string
    /// of a test that names any other database than ge_deals_test_* is refused before anything connects.
    /// </summary>
    public static string Guard(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString).Database is { } name && name.StartsWith(Prefix, StringComparison.Ordinal) && name.Length > Prefix.Length
            ? connectionString
            : throw new InvalidOperationException("A test may use only a database named ge_deals_test_*.");

    public AppDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configure(options, ConnectionString);
        return new AppDbContext(options.Options);
    }

    public async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = NewContext();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.EnsureDeletedAsync();
                return;
            }
            // PostgreSQL's own autovacuum can be in the database for a moment, and the app role may not end it.
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InsufficientPrivilege && attempt < 20)
            {
                await Task.Delay(500);
            }
        }
    }
}
