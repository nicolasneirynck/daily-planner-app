using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Planning.Domain.PlannedActivities;
using Planning.Domain.TimeBlocks;
using Planning.Persistence;
using Testcontainers.PostgreSql;

namespace Planning.Persistence.Tests.Migrations;

public class RemovePlanningSoftDeletesShould : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    [Fact]
    public async Task RemoveSoftDeletedPlannedActivitiesWithoutRevivingThem()
    {
        // Arrange
        await using var dbContext = CreateContext();
        
        var migrator = dbContext.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261122121318_AddPlannedActivityImportance");

        var userId = Guid.NewGuid().ToString();
        dbContext.Users.Add(new IdentityUser { Id = userId, UserName = "user@example.com" });

        var block = new TimeBlock
        {
            UserId = userId,
            Name = "Morning",
            SortOrder = 1,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(12, 0)
        };
        
        dbContext.TimeBlocks.Add(block);
        await dbContext.SaveChangesAsync();

        var date = new DateOnly(2026, 11, 29);
        
        var softDeleted = new PlannedActivity
        {
            UserId = userId,
            Name = "Soft deleted",
            Date = date,
            TimeBlockId = block.Id
        };
        
        var active = new PlannedActivity
        {
            UserId = userId,
            Name = "Keep this activity",
            Date = date,
            TimeBlockId = block.Id
        };
        dbContext.PlannedActivities.AddRange(softDeleted, active);
        await dbContext.SaveChangesAsync();

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"PlannedActivity\" SET \"IsDeleted\" = TRUE WHERE \"Id\" = {softDeleted.Id}");

        // Act
        await migrator.MigrateAsync();

        // Assert
        await using var reopenedContext = CreateContext();
        (await reopenedContext.PlannedActivities.AnyAsync(row => row.Id == softDeleted.Id))
            .ShouldBeFalse();
        (await reopenedContext.PlannedActivities.AnyAsync(row => row.Id == active.Id))
            .ShouldBeTrue();
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options);
    }
}
