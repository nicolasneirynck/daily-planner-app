using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Planning.Domain.PlannedActivities;
using Planning.Domain.TimeBlocks;
using Planning.Persistence.PlannedActivities;
using Testcontainers.PostgreSql;

namespace Planning.Persistence.Tests.Migrations;

public class AddStepRestoreOperationsShould : IAsyncLifetime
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
    public async Task RejectDuplicateRestoreOperationForSameActivity()
    {
        // Arrange
        await using var dbContext = CreateContext();
        var activity = await AddActivityWithStepsAsync(dbContext);
        var operationId = Guid.NewGuid();
        dbContext.StepRestoreOperations.Add(new StepRestoreOperation(
            activity.Id, operationId, activity.Steps[0].Id));
        await dbContext.SaveChangesAsync();

        // Act
        dbContext.StepRestoreOperations.Add(new StepRestoreOperation(
            activity.Id, operationId, activity.Steps[1].Id));
        var exception = await Should.ThrowAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());

        // Assert
        var error = exception.InnerException.ShouldBeOfType<PostgresException>();
        error.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        error.ConstraintName.ShouldBe("IX_StepRestoreOperation_PlannedActivityId_OperationId");
    }

    [Fact]
    public async Task AllowSameOperationIdForDifferentActivities()
    {
        // Arrange
        await using var dbContext = CreateContext();
        var first = await AddActivityWithStepsAsync(dbContext);
        var second = await AddActivityWithStepsAsync(dbContext);
        var operationId = Guid.NewGuid();

        // Act
        dbContext.StepRestoreOperations.AddRange(
            new StepRestoreOperation(first.Id, operationId, first.Steps[0].Id),
            new StepRestoreOperation(second.Id, operationId, second.Steps[0].Id));
        await dbContext.SaveChangesAsync();

        // Assert
        var activityIds = await dbContext.StepRestoreOperations
            .Where(operation => operation.OperationId == operationId)
            .Select(operation => operation.PlannedActivityId)
            .ToArrayAsync();
        activityIds.ShouldBe([first.Id, second.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task KeepRestoreOperationAfterDeletingRestoredStep()
    {
        // Arrange
        await using var dbContext = CreateContext();
        var activity = await AddActivityWithStepsAsync(dbContext);
        var operationId = Guid.NewGuid();
        var stepId = activity.Steps[0].Id;
        dbContext.StepRestoreOperations.Add(new StepRestoreOperation(activity.Id, operationId, stepId));
        await dbContext.SaveChangesAsync();

        // Act
        var deleted = await dbContext.PlannedActivitySteps
            .Where(step => step.Id == stepId)
            .ExecuteDeleteAsync();

        // Assert
        deleted.ShouldBe(1);
        var saved = await dbContext.StepRestoreOperations.AsNoTracking()
            .SingleAsync(operation => operation.PlannedActivityId == activity.Id &&
                                      operation.OperationId == operationId);
        saved.RestoredStepId.ShouldBe(stepId);
    }

    [Fact]
    public async Task RemoveRestoreOperationsWhenActivityIsDeleted()
    {
        // Arrange
        await using var dbContext = CreateContext();
        var activity = await AddActivityWithStepsAsync(dbContext);
        dbContext.StepRestoreOperations.AddRange(
            new StepRestoreOperation(activity.Id, Guid.NewGuid(), activity.Steps[0].Id),
            new StepRestoreOperation(activity.Id, Guid.NewGuid(), activity.Steps[1].Id));
        await dbContext.SaveChangesAsync();

        // Act
        var deleted = await dbContext.PlannedActivities
            .Where(item => item.Id == activity.Id)
            .ExecuteDeleteAsync();

        // Assert
        deleted.ShouldBe(1);
        (await dbContext.StepRestoreOperations
            .AnyAsync(operation => operation.PlannedActivityId == activity.Id)).ShouldBeFalse();
    }

    private static async Task<PlannedActivity> AddActivityWithStepsAsync(ApplicationDbContext dbContext)
    {
        var userId = Guid.NewGuid().ToString();
        dbContext.Users.Add(new IdentityUser { Id = userId, UserName = $"user-{userId}@example.com" });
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
            Date = new DateOnly(2026, 12, 20),
            TimeBlockId = block.Id
        };
        activity.StepPlan.AddStep("Gather notes");
        activity.StepPlan.AddStep("Draft outline");
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();
        return activity;
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options);
    }
}
