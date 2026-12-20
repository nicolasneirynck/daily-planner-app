using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Planning.Domain.PlannedActivities;
using Planning.Persistence;
using Planning.Persistence.PlannedActivities;
using Planning.Services.PlannedActivities;
using Planning.Services.Tests.Fixtures;
using Planning.Shared.PlannedActivities;
using static Planning.Services.Tests.Fixtures.PlanningServiceTestHelper;

namespace Planning.Services.Tests.PlannedActivities;

[Collection("PlanningDatabase")]
public class RestoreStepShould(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task RestoreCompletedMiddleStepAndPreserveRemainingStepsWhenReopened()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var activity = await AddActivityAsync(dbContext, userId);
        var first = activity.StepPlan.AddStep("Gather notes");
        var removed = activity.StepPlan.AddStep("Draft outline");
        var last = activity.StepPlan.AddStep("Present slides");
        last.SetCompletion(true);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        (await service.DeleteStepAsync(activity.Id, removed.Id)).IsSuccess.ShouldBeTrue();

        await using var restoreContext = fixture.CreateContext();
        var restoreService = CreateAuthenticatedPlannedActivityService(restoreContext, userId);
        var result = await restoreService.RestoreStepAsync(activity.Id,
            new RestoreStepRequest
            {
                OperationId = Guid.NewGuid(),
                Name = "Draft outline",
                IsCompleted = true,
                TargetPosition = 2
            });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldNotBe(removed.Id);
        (result.Value.Name, result.Value.SortOrder, result.Value.IsCompleted)
            .ShouldBe(("Draft outline", 2, true));

        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var reopened = await reopenedService.GetActivityAsync(activity.Id);
        reopened.IsSuccess.ShouldBeTrue();
        reopened.Value.Steps
            .Select(step => (step.Id, step.Name, step.SortOrder, step.IsCompleted))
            .ToArray()
            .ShouldBe([
                (first.Id, "Gather notes", 1, false),
                (result.Value.Id, "Draft outline", 2, true),
                (last.Id, "Present slides", 3, true)
            ]);
    }

    [Fact]
    public async Task RestoreStepAtOccupiedPositionAfterOrderChanged()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var activity = await AddActivityAsync(dbContext, userId);
        var first = activity.StepPlan.AddStep("Gather notes");
        var removed = activity.StepPlan.AddStep("Draft outline");
        var last = activity.StepPlan.AddStep("Present slides");
        first.SetCompletion(true);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        (await service.DeleteStepAsync(activity.Id, removed.Id)).IsSuccess.ShouldBeTrue();

        await using var moveContext = fixture.CreateContext();
        var moveService = CreateAuthenticatedPlannedActivityService(moveContext, userId);
        (await moveService.MoveStepAsync(activity.Id, last.Id, 1)).IsSuccess.ShouldBeTrue();

        await using var restoreContext = fixture.CreateContext();
        var restoreService = CreateAuthenticatedPlannedActivityService(restoreContext, userId);
        var result = await restoreService.RestoreStepAsync(activity.Id,
            new RestoreStepRequest
            {
                OperationId = Guid.NewGuid(),
                Name = "Draft outline",
                IsCompleted = false,
                TargetPosition = 2
            });

        result.IsSuccess.ShouldBeTrue();

        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var reopened = await reopenedService.GetActivityAsync(activity.Id);
        reopened.Value.Steps
            .Select(step => (step.Id, step.SortOrder, step.IsCompleted))
            .ToArray()
            .ShouldBe([
                (last.Id, 1, false),
                (result.Value.Id, 2, false),
                (first.Id, 3, true)
            ]);
    }

    [Fact]
    public async Task RestoreStepOnlyOnceForRepeatedOperation()
    {
        // Arrange
        var activity = await CreateActivityAsync();
        var request = CreateRequest();
        var first = await RestoreAsync(activity, request);
        first.IsSuccess.ShouldBeTrue();

        // Act
        var retry = await RestoreAsync(activity, request);

        // Assert
        first.Status.ShouldBe(ResultStatus.Created);
        retry.IsSuccess.ShouldBeTrue();
        retry.Status.ShouldBe(ResultStatus.Ok);
        retry.Value.Id.ShouldBe(first.Value.Id);
        await AssertSingleRestorationAsync(activity.Id, request.OperationId, first.Value.Id);
    }

    [Fact]
    public async Task ReturnCurrentStepStateForRepeatedOperation()
    {
        // Arrange
        var activity = await CreateActivityAsync();
        var request = CreateRequest();
        var first = await RestoreAsync(activity, request);
        first.IsSuccess.ShouldBeTrue();
        
        await using var dbContext = fixture.CreateContext();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, activity.UserId);
        var added = await service.AddStepAsync(activity.Id,
            new AddPlannedActivityStepRequest { Name = "Gather notes" });
        added.IsSuccess.ShouldBeTrue();
        
        await using var moveContext = fixture.CreateContext();
        var moveService = CreateAuthenticatedPlannedActivityService(moveContext, activity.UserId);
        (await moveService.MoveStepAsync(activity.Id, added.Value.Id, 1)).IsSuccess.ShouldBeTrue();
        
        await using var completionContext = fixture.CreateContext();
        var completionService = CreateAuthenticatedPlannedActivityService(completionContext, activity.UserId);
        (await completionService.SetStepCompletionAsync(activity.Id, first.Value.Id, true)).IsSuccess.ShouldBeTrue();

        // Act
        var retry = await RestoreAsync(activity, request);

        // Assert
        retry.IsSuccess.ShouldBeTrue();
        retry.Status.ShouldBe(ResultStatus.Ok);
        (retry.Value.Id, retry.Value.SortOrder, retry.Value.IsCompleted)
            .ShouldBe((first.Value.Id, 2, true));
        await using var reopened = fixture.CreateContext();
        var steps = await reopened.PlannedActivitySteps.Where(step => step.PlannedActivityId == activity.Id)
            .OrderBy(step => step.SortOrder).ToListAsync();
        steps.Select(step => (step.Id, step.IsCompleted))
            .ShouldBe([(added.Value.Id, false), (first.Value.Id, true)]);
    }

    [Fact]
    public async Task KeepDeletedStepRemovedForRepeatedOperation()
    {
        // Arrange
        var activity = await CreateActivityAsync();
        var request = CreateRequest();
        var first = await RestoreAsync(activity, request);
        first.IsSuccess.ShouldBeTrue();
        
        await using var dbContext = fixture.CreateContext();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, activity.UserId);
        (await service.DeleteStepAsync(activity.Id, first.Value.Id)).IsSuccess.ShouldBeTrue();

        // Act
        var retry = await RestoreAsync(activity, request);

        // Assert
        retry.Status.ShouldBe(ResultStatus.NotFound);
        (await dbContext.PlannedActivitySteps.AnyAsync(step => step.PlannedActivityId == activity.Id))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task IgnoreChangedStepDetailsForRepeatedOperation()
    {
        // Arrange
        var activity = await CreateActivityAsync();
        var request = CreateRequest();
        var first = await RestoreAsync(activity, request);
        first.IsSuccess.ShouldBeTrue();

        // Act
        var retry = await RestoreAsync(activity, new RestoreStepRequest
        {
            OperationId = request.OperationId,
            Name = "Gather notes",
            IsCompleted = true,
            TargetPosition = 2
        });

        // Assert
        retry.IsSuccess.ShouldBeTrue();
        (retry.Value.Id, retry.Value.Name, retry.Value.IsCompleted, retry.Value.SortOrder)
            .ShouldBe((first.Value.Id, "Draft outline", false, 1));
        
        await AssertSingleRestorationAsync(activity.Id, request.OperationId, first.Value.Id);
    }

    [Fact]
    public async Task RestoreStepsIndependentlyForDifferentOperationIds()
    {
        // Arrange
        var activity = await CreateActivityAsync();
        var first = await RestoreAsync(activity, CreateRequest());
        first.IsSuccess.ShouldBeTrue();

        // Act
        var second = await RestoreAsync(activity, CreateRequest());

        // Assert
        second.IsSuccess.ShouldBeTrue();
        second.Value.Id.ShouldNotBe(first.Value.Id);
        
        await using var dbContext = fixture.CreateContext();
        var ids = await dbContext.PlannedActivitySteps.Where(step => step.PlannedActivityId == activity.Id)
            .OrderBy(step => step.SortOrder).Select(step => step.Id).ToArrayAsync();
        ids.ShouldBe([second.Value.Id, first.Value.Id]);
    }

    [Fact]
    public async Task RestoreStepOnlyOnceForConcurrentRequests()
    {
        // Arrange
        var activity = await CreateActivityAsync();
        var request = CreateRequest();
        
        await using var gate = fixture.CreateContext();
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        
        await first.Database.OpenConnectionAsync();
        await second.Database.OpenConnectionAsync();
        
        var firstPid = ((NpgsqlConnection)first.Database.GetDbConnection()).ProcessID;
        var secondPid = ((NpgsqlConnection)second.Database.GetDbConnection()).ProcessID;
        
        var firstService = CreateAuthenticatedPlannedActivityService(first, activity.UserId);
        var secondService = CreateAuthenticatedPlannedActivityService(second, activity.UserId);

        // Hold the activity row until PostgreSQL confirms both requests are waiting.
        await using var transaction = await gate.Database.BeginTransactionAsync();
        await gate.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT "Id" FROM "PlannedActivity" WHERE "Id" = {activity.Id} FOR UPDATE
            """);

        // Act
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var firstTask = firstService.RestoreStepAsync(activity.Id, request, timeout.Token);
        var secondTask = secondService.RestoreStepAsync(activity.Id, request, timeout.Token);
        
        await WaitForBlockedRequestsAsync(gate, firstPid, secondPid, timeout.Token);
        
        await transaction.CommitAsync();
        var results = await Task.WhenAll(firstTask, secondTask);

        // Assert
        results.ShouldAllBe(result => result.IsSuccess);
        results.Select(result => result.Status).ShouldBe([ResultStatus.Created, ResultStatus.Ok], ignoreOrder: true);
        results[1].Value.Id.ShouldBe(results[0].Value.Id);
        await AssertSingleRestorationAsync(activity.Id, request.OperationId, results[0].Value.Id);
    }

    [Fact]
    public async Task RejectAnotherUsersActivityWithoutAddingStep()
    {
        var currentUserId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        await AddUserWithTimeBlocksAsync(dbContext, currentUserId);
        var activity = await AddActivityAsync(dbContext, otherUserId);
        var existing = activity.StepPlan.AddStep("Gather notes");
        await dbContext.SaveChangesAsync();
        var operationId = Guid.NewGuid();
        dbContext.StepRestoreOperations.Add(new StepRestoreOperation(activity.Id, operationId, existing.Id));
        await dbContext.SaveChangesAsync();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, currentUserId);

        var result = await service.RestoreStepAsync(activity.Id,
            new RestoreStepRequest
            {
                OperationId = operationId,
                Name = "Private step",
                IsCompleted = true,
                TargetPosition = 1
            });

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        var savedSteps = await reopenedContext.PlannedActivitySteps.AsNoTracking()
            .Where(step => step.PlannedActivityId == activity.Id)
            .ToListAsync();
        savedSteps.Single().Id.ShouldBe(existing.Id);
        await AssertSingleRestorationAsync(activity.Id, operationId, existing.Id);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("   ", 1)]
    [InlineData("Draft outline", 0)]
    [InlineData("Draft outline", 3)]
    [InlineData("Draft outline", 1, true)]
    public async Task RejectInvalidStepDetailsWithoutChangingSavedPlan(
        string name, int targetPosition, bool emptyOperationId = false)
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var activity = await AddActivityAsync(dbContext, userId);
        var existing = activity.StepPlan.AddStep("Gather notes");
        await dbContext.SaveChangesAsync();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);

        var result = await service.RestoreStepAsync(activity.Id,
            new RestoreStepRequest
            {
                OperationId = emptyOperationId ? Guid.Empty : Guid.NewGuid(),
                Name = name,
                IsCompleted = true,
                TargetPosition = targetPosition
            });

        result.Status.ShouldBe(ResultStatus.Invalid);
        await using var reopenedContext = fixture.CreateContext();
        (await reopenedContext.StepRestoreOperations.AnyAsync(operation => operation.PlannedActivityId == activity.Id))
            .ShouldBeFalse();
        var savedSteps = await reopenedContext.PlannedActivitySteps.AsNoTracking()
            .Where(step => step.PlannedActivityId == activity.Id)
            .ToListAsync();
        savedSteps.Select(step => (step.Id, step.Name, step.SortOrder, step.IsCompleted))
            .ShouldBe([(existing.Id, "Gather notes", 1, false)]);
    }

    /// <summary>
    /// Requests an incomplete "Draft outline" step at position 1.
    /// Each call generates a new operation ID. Reuse the same ID to simulate a retry.
    /// </summary>
    private static RestoreStepRequest CreateRequest() => new()
    {
        OperationId = Guid.NewGuid(),
        Name = "Draft outline",
        IsCompleted = false,
        TargetPosition = 1
    };

    /// <summary>
    /// Saves an activity without steps for a new user in a separate database context.
    /// </summary>
    /// <returns>The saved activity, detached from the context that created it.</returns>
    private async Task<PlannedActivity> CreateActivityAsync()
    {
        await using var dbContext = fixture.CreateContext();
        return await AddActivityAsync(dbContext, Guid.NewGuid().ToString());
    }

    /// <summary>
    /// Runs the restore request as the activity's owner. Each call uses a fresh database
    /// context so retries read the saved state without reusing tracked entities.
    /// </summary>
    private async Task<Result<PlannedActivityStepDto>> RestoreAsync(
        PlannedActivity activity, RestoreStepRequest request)
    {
        await using var dbContext = fixture.CreateContext();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, activity.UserId);
        return await service.RestoreStepAsync(activity.Id, request);
    }

    /// <summary>
    /// Checks that the activity has exactly one saved step and one restore operation,
    /// and that <paramref name="operationId"/> points to the expected step <paramref name="stepId"/>.
    /// </summary>
    private async Task AssertSingleRestorationAsync(int activityId, Guid operationId, int stepId)
    {
        await using var dbContext = fixture.CreateContext();
        var saved = await dbContext.PlannedActivitySteps.SingleAsync(step => step.PlannedActivityId == activityId);
        saved.Id.ShouldBe(stepId);
        var operation = await dbContext.StepRestoreOperations.SingleAsync(item => item.PlannedActivityId == activityId);
        (operation.OperationId, operation.RestoredStepId).ShouldBe((operationId, stepId));
    }

    /// <summary>
    /// Polls PostgreSQL until both restore requests are waiting for locks.
    /// This lets the test release the activity row lock only after the requests overlap.
    /// </summary>
    /// <param name="gate">The context holding the activity row lock.</param>
    /// <param name="firstPid">The PostgreSQL process ID of the first restore connection.</param>
    /// <param name="secondPid">The PostgreSQL process ID of the second restore connection.</param>
    /// <param name="ct">Cancels the wait when the test times out.</param>
    private static async Task WaitForBlockedRequestsAsync(
        ApplicationDbContext gate, int firstPid, int secondPid, CancellationToken ct)
    {
        while (!await gate.Database.SqlQuery<bool>($"""
                   SELECT cardinality(pg_blocking_pids({firstPid})) > 0
                      AND cardinality(pg_blocking_pids({secondPid})) > 0 AS "Value"
                   """).SingleAsync(ct))
        {
            await Task.Delay(20, ct);
        }
    }

    /// <summary>
    /// Creates the user and their time blocks, then saves "Prepare presentation"
    /// without steps in the user's first time block.
    /// </summary>
    /// <returns>The saved activity, still tracked by <paramref name="dbContext"/>.</returns>
    private static async Task<PlannedActivity> AddActivityAsync(ApplicationDbContext dbContext, string userId)
    {
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = new PlannedActivity
        {
            UserId = userId,
            Name = "Prepare presentation",
            Date = new DateOnly(2026, 12, 12),
            TimeBlockId = blocks[0].Id
        };
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();
        return activity;
    }
}
