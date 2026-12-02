using System.Security.Claims;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Planning.Domain.PlannedActivities;
using Planning.Services.PlannedActivities;
using Planning.Services.Tests.Fakers;
using Planning.Services.Tests.Fixtures;
using Planning.Shared.PlannedActivities;
using static Planning.Services.Tests.Fixtures.PlanningServiceTestHelper;

namespace Planning.Services.Tests.PlannedActivities;

[Collection("PlanningDatabase")]
public class AddStepShould(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RejectAStepWithoutAName(string? name)
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var activity = await AddActivityAsync(dbContext, userId);
        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        var stepCountBefore = await dbContext.PlannedActivitySteps.CountAsync();

        var result = await service.AddStepAsync(activity.Id,
            new AddPlannedActivityStepRequest { Name = name! });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorMessage
            .ShouldBe(StepRules.NameRequiredMessage);
        (await dbContext.PlannedActivitySteps.CountAsync()).ShouldBe(stepCountBefore);
    }

    [Fact]
    public async Task RejectAStepWithANameLongerThan250Characters()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var activity = await AddActivityAsync(dbContext, userId);
        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        var stepCountBefore = await dbContext.PlannedActivitySteps.CountAsync();

        var result = await service.AddStepAsync(activity.Id,
            new AddPlannedActivityStepRequest { Name = new string('a', 251) });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorMessage
            .ShouldBe(StepRules.NameTooLongMessage);
        (await dbContext.PlannedActivitySteps.CountAsync()).ShouldBe(stepCountBefore);
    }

    [Fact]
    public async Task RejectAStepForAMissingActivity()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        await AddUserWithTimeBlocksAsync(dbContext, userId);
        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);
        var stepCountBefore = await dbContext.PlannedActivitySteps.CountAsync();

        var result = await service.AddStepAsync(int.MaxValue,
            new AddPlannedActivityStepRequest { Name = "Gather notes" });

        result.Status.ShouldBe(ResultStatus.NotFound);
        (await dbContext.PlannedActivitySteps.CountAsync()).ShouldBe(stepCountBefore);
    }

    [Fact]
    public async Task RejectAStepForAnotherUsersActivity()
    {
        var currentUserId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        await AddUserWithTimeBlocksAsync(dbContext, currentUserId);
        var activity = await AddActivityAsync(dbContext, otherUserId);
        var service = CreateAuthenticatedPlannedActivityService(dbContext, currentUserId);
        var stepCountBefore = await dbContext.PlannedActivitySteps.CountAsync();

        var result = await service.AddStepAsync(activity.Id,
            new AddPlannedActivityStepRequest { Name = "Gather notes" });

        result.Status.ShouldBe(ResultStatus.NotFound);
        (await dbContext.PlannedActivitySteps.CountAsync()).ShouldBe(stepCountBefore);
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        await using var dbContext = fixture.CreateContext();
        var service = new PlannedActivityService(dbContext,
            new FakeSessionContextProvider(new ClaimsPrincipal()));

        var result = await service.AddStepAsync(42,
            new AddPlannedActivityStepRequest { Name = "Gather notes" });

        result.Status.ShouldBe(ResultStatus.Unauthorized);
    }

    [Fact]
    public async Task SaveEachStepImmediatelyAndReturnStepsWhenActivityIsReopened()
    {
        var userId = Guid.NewGuid().ToString();
        await using var dbContext = fixture.CreateContext();
        var activity = await AddActivityAsync(dbContext, userId);
        var service = CreateAuthenticatedPlannedActivityService(dbContext, userId);

        var first = await service.AddStepAsync(activity.Id,
            new AddPlannedActivityStepRequest { Name = "Gather notes" });
        first.IsSuccess.ShouldBeTrue();
        first.Value.SortOrder.ShouldBe(1);

        await using var reopenedContext = fixture.CreateContext();
        var reopenedService = CreateAuthenticatedPlannedActivityService(reopenedContext, userId);
        var firstRead = await reopenedService.GetActivityAsync(activity.Id);
        firstRead.Value.Steps.Select(step => step.Name).ToArray()
            .ShouldBe(["Gather notes"]);

        var second = await reopenedService.AddStepAsync(activity.Id,
            new AddPlannedActivityStepRequest { Name = "Draft outline" });
        second.IsSuccess.ShouldBeTrue();
        second.Value.SortOrder.ShouldBe(2);

        await using var finalContext = fixture.CreateContext();
        var finalService = CreateAuthenticatedPlannedActivityService(finalContext, userId);
        var finalRead = await finalService.GetActivityAsync(activity.Id);
        finalRead.IsSuccess.ShouldBeTrue();
        finalRead.Value.Steps.Select(step => step.Name).ToArray()
            .ShouldBe(["Gather notes", "Draft outline"]);
        finalRead.Value.Steps.Select(step => step.SortOrder).ToArray()
            .ShouldBe([1, 2]);
    }

    private static async Task<PlannedActivity> AddActivityAsync(Persistence.ApplicationDbContext dbContext, string userId)
    {
        var blocks = await AddUserWithTimeBlocksAsync(dbContext, userId);
        var activity = new PlannedActivity
        {
            UserId = userId,
            Name = "Prepare presentation",
            Date = new DateOnly(2026, 12, 1),
            TimeBlockId = blocks[0].Id
        };
        dbContext.PlannedActivities.Add(activity);
        await dbContext.SaveChangesAsync();
        return activity;
    }
}
