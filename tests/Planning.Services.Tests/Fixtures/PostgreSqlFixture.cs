using Microsoft.EntityFrameworkCore;
using Planning.Persistence;
using Testcontainers.PostgreSql;

namespace Planning.Services.Tests.Fixtures;

/// <summary>
/// Provides a PostgreSQL test container with the application database migrations applied.
/// </summary>
public class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    /// <summary>
    /// Starts the PostgreSQL container and applies the database migrations before tests run.
    /// </summary>
    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var dbContext = CreateContext();
        await dbContext.Database.MigrateAsync();
    }

    /// <summary>
    /// Creates a new database context connected to the test container.
    /// </summary>
    /// <returns>A context that the caller is responsible for disposing.</returns>
    public ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options);
    }

    /// <summary>
    /// Disposes the PostgreSQL container after the tests finish.
    /// </summary>
    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}
