using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Planning.Domain.PlannedActivities;
using Planning.Domain.TimeBlocks;
using Testcontainers.PostgreSql;

namespace Planning.Persistence.Tests.Migrations;

public class DeferPlannedActivityStepOrderUniquenessShould : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var dbContext = CreateContext();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    [Fact]
    public async Task AllowTemporaryDuplicateSortOrdersWhenFinalOrderIsValid()
    {
        await using var dbContext = CreateContext();
        var (activity, first, second, third) = await AddActivityWithStepsAsync(dbContext);

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "PlannedActivityStep" SET "SortOrder" = {3} WHERE "Id" = {first.Id}
            """);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "PlannedActivityStep" SET "SortOrder" = {1} WHERE "Id" = {second.Id}
            """);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "PlannedActivityStep" SET "SortOrder" = {2} WHERE "Id" = {third.Id}
            """);

        await transaction.CommitAsync();

        await using var reopenedContext = CreateContext();

        var savedSteps = await reopenedContext.PlannedActivitySteps
            .AsNoTracking()
            .Where(step => step.PlannedActivityId == activity.Id)
            .OrderBy(step => step.SortOrder)
            .Select(step => new { step.Id, step.SortOrder })
            .ToArrayAsync();

        savedSteps.Select(step => (step.Id, step.SortOrder)).ToArray()
            .ShouldBe([(second.Id, 1), (third.Id, 2), (first.Id, 3)]);
    }

    [Fact]
    public async Task RejectDuplicateFinalSortOrdersAtCommitAndPreserveSavedOrder()
    {
        await using var dbContext = CreateContext();
        var (activity, first, second, third) = await AddActivityWithStepsAsync(dbContext);
        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "PlannedActivityStep" SET "SortOrder" = {2} WHERE "Id" = {first.Id}
            """);

        var exception = await Should.ThrowAsync<PostgresException>(() => transaction.CommitAsync());
        exception.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);

        await using var reopenedContext = CreateContext();
        var savedSteps = await reopenedContext.PlannedActivitySteps
            .AsNoTracking()
            .Where(step => step.PlannedActivityId == activity.Id)
            .OrderBy(step => step.SortOrder)
            .Select(step => new { step.Id, step.SortOrder })
            .ToArrayAsync();
        savedSteps.Select(step => (step.Id, step.SortOrder)).ToArray()
            .ShouldBe([(first.Id, 1), (second.Id, 2), (third.Id, 3)]);
    }

    private static async Task<(PlannedActivity Activity, PlannedActivityStep First,
        PlannedActivityStep Second, PlannedActivityStep Third)> AddActivityWithStepsAsync(
        ApplicationDbContext dbContext)
    {
        var userId = Guid.NewGuid().ToString();
        dbContext.Users.Add(new IdentityUser
        {
            Id = userId,
            UserName = $"user-{userId}@example.com"
        });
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
        var first = activity.StepPlan.AddStep("Gather notes");
        var second = activity.StepPlan.AddStep("Draft outline");
        var third = activity.StepPlan.AddStep("Present slides");
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        return (activity, first, second, third);
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options);
    }
}
