using System.Security.Claims;
using Ardalis.Result;
using Planning.Domain.PlannedActivities;
using Planning.Services.PlannedActivities;
using Planning.Services.Tests.Fakers;
using Planning.Services.Tests.Fixtures;
using static Planning.Services.Tests.Fixtures.PlanningServiceTestHelper;

namespace Planning.Services.Tests.PlannedActivities;

[Collection("PlanningDatabase")]
public class MoveStepShould(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task MoveStepAcrossSparseSortOrdersAndPreserveDetailsWhenReopened()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();

        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var first = activity.StepPlan.AddStep("Gather notes");
        var removed = activity.StepPlan.AddStep("Draft outline");
        var third = activity.StepPlan.AddStep("Practice talk");
        var last = activity.StepPlan.AddStep("Present slides");
        first.SetCompletion(true);
        last.SetCompletion(true);
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        (await service.DeleteStepAsync(activity.Id, removed.Id)).IsSuccess.ShouldBeTrue();

        await using var moveContext = fixture.CreateContext();
        var moveService = CreateAuthenticatedPlannedActivityService(moveContext, userId);

        var result = await moveService.MoveStepAsync(activity.Id, last.Id, 1);

        result.IsSuccess.ShouldBeTrue();

        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);

        var reopenedActivity = await reopenedService.GetActivityAsync(activity.Id);
        reopenedActivity.IsSuccess.ShouldBeTrue();
        reopenedActivity.Value.Steps
            .Select(step => (step.Id, step.Name, step.SortOrder, step.IsCompleted))
            .ToArray()
            .ShouldBe([
                (last.Id, "Present slides", 1, true),
                (first.Id, "Gather notes", 2, true),
                (third.Id, "Practice talk", 3, false)
            ]);
    }

    [Fact]
    public async Task SwapStepsAtAdjacentPositionsAndPreserveDetailsWhenReopened()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var first = activity.StepPlan.AddStep("Gather notes");
        var second = activity.StepPlan.AddStep("Draft outline");
        var third = activity.StepPlan.AddStep("Practice talk");
        first.SetCompletion(true);
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        await using var moveContext = fixture.CreateContext();
        var moveService = CreateAuthenticatedPlannedActivityService(moveContext, userId);

        // Act
        // Both positions are occupied. Intermediate updates require the unique
        // sort-order constraint to be checked at commit.
        var result = await moveService.MoveStepAsync(activity.Id, second.Id, 1);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var reopenedActivity = await reopenedService.GetActivityAsync(activity.Id);
        reopenedActivity.IsSuccess.ShouldBeTrue();
        reopenedActivity.Value.Steps
            .Select(step => (step.Id, step.Name, step.SortOrder, step.IsCompleted))
            .ToArray()
            .ShouldBe([
                (second.Id, "Draft outline", 1, false),
                (first.Id, "Gather notes", 2, true),
                (third.Id, "Practice talk", 3, false)
            ]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task RejectInvalidTargetPositionWithoutChangingSavedOrder(int targetPosition)
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var first = activity.StepPlan.AddStep("Gather notes");
        var second = activity.StepPlan.AddStep("Draft outline");
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);

        var result = await service.MoveStepAsync(activity.Id, first.Id, targetPosition);

        result.Status.ShouldBe(ResultStatus.Invalid);
        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var reopenedActivity = await reopenedService.GetActivityAsync(activity.Id);
        reopenedActivity.Value.Steps.Select(step => (step.Id, step.SortOrder)).ToArray()
            .ShouldBe([(first.Id, 1), (second.Id, 2)]);
    }

    [Fact]
    public async Task RejectStepFromAnotherActivityWithoutChangingEitherPlan()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var requestedActivity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var requestedStep = requestedActivity.StepPlan.AddStep("Gather notes");
        var otherActivity = NewActivity(userId, blocks[0].Id, "Clean the kitchen");
        var otherStep = otherActivity.StepPlan.AddStep("Clear the counter");
        dbContext.PlannedActivities.AddRange(requestedActivity, otherActivity);
        await dbContext.SaveChangesAsync();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);

        var result = await service.MoveStepAsync(requestedActivity.Id, otherStep.Id, 1);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var requested = await reopenedService.GetActivityAsync(requestedActivity.Id);
        var other = await reopenedService.GetActivityAsync(otherActivity.Id);
        requested.Value.Steps.Select(step => (step.Id, step.SortOrder)).ToArray()
            .ShouldBe([(requestedStep.Id, 1)]);
        other.Value.Steps.Select(step => (step.Id, step.SortOrder)).ToArray()
            .ShouldBe([(otherStep.Id, 1)]);
    }

    [Fact]
    public async Task RejectAnotherUsersActivityWithoutChangingItsSteps()
    {
        var currentUserId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        await AddUserWithTimeBlocksAsync(dbContext, currentUserId);
        var otherBlocks = await AddUserWithTimeBlocksAsync(dbContext, otherUserId);
        var activity = NewActivity(otherUserId, otherBlocks[0].Id, "Private activity");
        var first = activity.StepPlan.AddStep("Gather notes");
        var second = activity.StepPlan.AddStep("Draft outline");
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, currentUserId);

        var result = await service.MoveStepAsync(activity.Id, second.Id, 1);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, otherUserId);
        var reopenedActivity = await reopenedService.GetActivityAsync(activity.Id);
        reopenedActivity.Value.Steps.Select(step => (step.Id, step.SortOrder)).ToArray()
            .ShouldBe([(first.Id, 1), (second.Id, 2)]);
    }

    [Fact]
    public async Task RejectUnauthenticatedUser()
    {
        await using var dbContext = fixture.CreateContext();
        var service = new PlannedActivityService(dbContext,
            new FakeSessionContextProvider(new ClaimsPrincipal()));

        var result = await service.MoveStepAsync(42, 7, 1);

        result.Status.ShouldBe(ResultStatus.Unauthorized);
    }

    private static PlannedActivity NewActivity(string userId, int blockId, string name) => new()
    {
        UserId = userId,
        Name = name,
        Date = new DateOnly(2026, 12, 12),
        TimeBlockId = blockId
    };
}
