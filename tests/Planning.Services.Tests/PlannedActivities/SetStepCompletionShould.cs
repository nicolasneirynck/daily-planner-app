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
public class SetStepCompletionShould(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task SaveOnlyTheSelectedStepAndReturnStatusesWhenActivityIsReopened(
        bool initialStatus, bool updatedStatus)
    {
        var userId = Guid.NewGuid().ToString();
        
        await using var dbContext = fixture.CreateContext();
        
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        var selectedStep = activity.StepPlan.AddStep("Gather notes");
        var otherStep = activity.StepPlan.AddStep("Draft outline");
        
        selectedStep.SetCompletion(initialStatus);
        otherStep.SetCompletion(initialStatus);
        
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        
        var result = await service.SetStepCompletionAsync(
            activity.Id, selectedStep.Id, updatedStatus);

        result.IsSuccess.ShouldBeTrue();

        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var reopenedActivity = await reopenedService.GetActivityAsync(activity.Id);

        reopenedActivity.IsSuccess.ShouldBeTrue();
        reopenedActivity.Value.Steps.Single(step => step.Id == selectedStep.Id)
            .IsCompleted.ShouldBe(updatedStatus);
        reopenedActivity.Value.Steps.Single(step => step.Id == otherStep.Id)
            .IsCompleted.ShouldBe(initialStatus);
    }

    [Fact]
    public async Task RejectAMissingStep()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = NewActivity(userId, blocks[0].Id, "Prepare presentation");
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();

        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        var result = await service.SetStepCompletionAsync(activity.Id, int.MaxValue, true);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task RejectAStepFromAnotherActivityWithoutChangingIt()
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
        var result = await service.SetStepCompletionAsync(
            requestedActivity.Id, otherStep.Id, true);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        (await reopenedContext.PlannedActivitySteps
            .AsNoTracking()
            .SingleAsync(step => step.Id == otherStep.Id))
            .IsCompleted.ShouldBeFalse();
    }

    [Fact]
    public async Task RejectAnotherUsersStepWithoutChangingIt()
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
        var result = await service.SetStepCompletionAsync(activity.Id, step.Id, true);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await using var reopenedContext = fixture.CreateContext();
        (await reopenedContext.PlannedActivitySteps
            .AsNoTracking()
            .SingleAsync(saved => saved.Id == step.Id))
            .IsCompleted.ShouldBeFalse();
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        await using var dbContext = fixture.CreateContext();
        var service = new PlannedActivityService(dbContext,
            new FakeSessionContextProvider(new ClaimsPrincipal()));

        var result = await service.SetStepCompletionAsync(42, 7, true);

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
