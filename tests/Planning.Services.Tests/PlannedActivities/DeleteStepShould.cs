using System.Security.Claims;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Planning.Domain.PlannedActivities;
using Planning.Services.PlannedActivities;
using Planning.Services.Tests.Fakers;
using Planning.Services.Tests.Fixtures;
using static Planning.Services.Tests.Fixtures.PlanningServiceTestHelper;

namespace Planning.Services.Tests.PlannedActivities;

[Collection("PlanningDatabase")]
public class DeleteStepShould(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task DeleteACompletedMiddleStepAndPreserveRemainingStepsWhenReopened()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var first = activity.StepPlan.AddStep("Gather notes");
        var removed = activity.StepPlan.AddStep("Draft outline");
        var last = activity.StepPlan.AddStep("Present slides");
        
        removed.SetCompletion(true);
        last.SetCompletion(true);
        
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        var result = await service.DeleteStepAsync(activity.Id, removed.Id);

        result.IsSuccess.ShouldBeTrue();

        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var reopenedActivity = await reopenedService.GetActivityAsync(activity.Id);

        reopenedActivity.IsSuccess.ShouldBeTrue();
        reopenedActivity.Value.Steps
            .Select(step => (step.Id, step.Name, step.SortOrder, step.IsCompleted))
            .ToArray()
            .ShouldBe([
                (first.Id, "Gather notes", 1, false),
                (last.Id, "Present slides", 3, true)
            ]);
    }

    [Fact]
    public async Task RejectAMissingStep()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var existingStep = activity.StepPlan.AddStep("Gather notes");
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        var result = await service.DeleteStepAsync(activity.Id, int.MaxValue);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        (await reopenedContext.PlannedActivitySteps.AsNoTracking()
            .AnyAsync(step => step.Id == existingStep.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task RejectAStepFromAnotherActivityWithoutDeletingIt()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var requestedActivity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var otherActivity = NewActivity(userId, blocks[0].Id, "Clean the kitchen");
        var otherStep = otherActivity.StepPlan.AddStep("Clear the counter");
        dbContext.PlannedActivities.AddRange(requestedActivity, otherActivity);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        var result = await service.DeleteStepAsync(requestedActivity.Id, otherStep.Id);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        (await reopenedContext.PlannedActivitySteps.AsNoTracking()
            .AnyAsync(step => step.Id == otherStep.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task RejectAnotherUsersStepWithoutDeletingIt()
    {
        var currentUserId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        await AddUserWithTimeBlocksAsync(dbContext, currentUserId);
        var otherBlocks = await AddUserWithTimeBlocksAsync(dbContext, otherUserId);
        var activity = NewActivity(otherUserId, otherBlocks[0].Id, "Private activity");
        var step = activity.StepPlan.AddStep("Gather notes");
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, currentUserId);
        var result = await service.DeleteStepAsync(activity.Id, step.Id);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        (await reopenedContext.PlannedActivitySteps.AsNoTracking()
            .AnyAsync(saved => saved.Id == step.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        await using var dbContext = fixture.CreateContext();
        var service = new PlannedActivityService(dbContext,
            new FakeSessionContextProvider(new ClaimsPrincipal()));

        var result = await service.DeleteStepAsync(42, 7);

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
