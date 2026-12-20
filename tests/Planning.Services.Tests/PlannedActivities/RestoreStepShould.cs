using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Planning.Domain.PlannedActivities;
using Planning.Persistence;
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
    public async Task RejectAnotherUsersActivityWithoutAddingStep()
    {
        var currentUserId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        await AddUserWithTimeBlocksAsync(dbContext, currentUserId);
        var activity = await AddActivityAsync(dbContext, otherUserId);
        var existing = activity.StepPlan.AddStep("Gather notes");
        await dbContext.SaveChangesAsync();
        var service = CreateAuthenticatedPlannedActivityService(dbContext, currentUserId);

        var result = await service.RestoreStepAsync(activity.Id,
            new RestoreStepRequest
            {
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
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("   ", 1)]
    [InlineData("Draft outline", 0)]
    [InlineData("Draft outline", 3)]
    public async Task RejectInvalidStepDetailsWithoutChangingSavedPlan(
        string name, int targetPosition)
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
                Name = name,
                IsCompleted = true,
                TargetPosition = targetPosition
            });

        result.Status.ShouldBe(ResultStatus.Invalid);
        await using var reopenedContext = fixture.CreateContext();
        var savedSteps = await reopenedContext.PlannedActivitySteps.AsNoTracking()
            .Where(step => step.PlannedActivityId == activity.Id)
            .ToListAsync();
        savedSteps.Select(step => (step.Id, step.Name, step.SortOrder, step.IsCompleted))
            .ShouldBe([(existing.Id, "Gather notes", 1, false)]);
    }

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
