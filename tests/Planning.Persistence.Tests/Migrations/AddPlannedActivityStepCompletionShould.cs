using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Planning.Domain.PlannedActivities;
using Planning.Domain.TimeBlocks;
using Planning.Persistence;
using Testcontainers.PostgreSql;

namespace Planning.Persistence.Tests.Migrations;

public class AddPlannedActivityStepCompletionShould : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    [Fact]
    public async Task PreserveExistingStepsAsIncompleteAndPersistCompletionAfterMigration()
    {
        await using var dbContext = CreateContext();
        var migrator = dbContext.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261201120000_AddPlannedActivitySteps");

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

        var activity = new PlannedActivity
        {
            UserId = userId,
            Name = "Prepare presentation",
            Date = new DateOnly(2026, 12, 12),
            TimeBlockId = block.Id
        };
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        // MigrateAsync("...AddPlannedActivitySteps") zet het databaseschema terug naar die versie
        // maar de draaiende DbContext gebruikt nog steeds het huidige EF-model, waarin IsCompleted al bestaat.
        // Daarom gebruikt de test SQL om de stap volgens het oude schema in te voegen.
        // Pas de volgende MigrateAsync() voegt de kolom toe en vult bestaande stappen met false
        
        /*
         * Databaseschema: de tabellen en kolommen die op dat moment écht in PostgreSQL bestaan. De migratieversie vertelt welke migraties daarop zijn toegepast.
           EF-model: de C#-klassen en configuratie waarmee de draaiende DbContext werkt. Die komen uit de code die nu draait en veranderen niet wanneer je de database naar een oudere migratie brengt.
         */
        var stepName = "Gather notes";
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PlannedActivityStep" ("PlannedActivityId", "Name", "SortOrder")
            VALUES ({activity.Id}, {stepName}, {1})
            """);

        await migrator.MigrateAsync();

        await using var updatedContext = CreateContext();
        var step = await updatedContext.PlannedActivitySteps
            .SingleAsync(item => item.PlannedActivityId == activity.Id);
        step.IsCompleted.ShouldBeFalse();

        step.SetCompletion(true);
        await updatedContext.SaveChangesAsync();

        await using var reopenedContext = CreateContext();
        var savedStep = await reopenedContext.PlannedActivitySteps
            .AsNoTracking()
            .SingleAsync(item => item.Id == step.Id);
        savedStep.IsCompleted.ShouldBeTrue();
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options);
    }
}
