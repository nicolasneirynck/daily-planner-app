using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Planning.Server.Tests.DayPlanning;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class RestoreStepShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Fact]
    public async Task PassStepDetailsToTheServiceAndReturnCreatedStep()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps/restore",
            new RestoreStepRequest
            {
                OperationId = Guid.NewGuid(),
                Name = "Draft outline",
                IsCompleted = true,
                TargetPosition = 2
            });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location?.ToString()
            .ShouldBe("/api/day-planning/activities/42/steps/7");
        app.PlannedActivityService.RestoredStepActivityId.ShouldBe(42);
        app.PlannedActivityService.RestoredStep?.Name.ShouldBe("Draft outline");
        app.PlannedActivityService.RestoredStep?.IsCompleted.ShouldBeTrue();
        app.PlannedActivityService.RestoredStep?.TargetPosition.ShouldBe(2);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("id").GetInt32().ShouldBe(7);
        body.RootElement.GetProperty("name").GetString().ShouldBe("Draft outline");
        body.RootElement.GetProperty("sortOrder").GetInt32().ShouldBe(2);
        body.RootElement.GetProperty("isCompleted").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        using var client = app.CreateClient();
        var callCountBefore = app.PlannedActivityService.RestoreStepCallCount;

        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps/restore",
            new RestoreStepRequest
            {
                OperationId = Guid.NewGuid(),
                Name = "Draft outline",
                IsCompleted = true,
                TargetPosition = 2
            });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        app.PlannedActivityService.RestoreStepCallCount.ShouldBe(callCountBefore);
    }

    [Fact]
    public async Task RejectInvalidStepDetails()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());
        var callCountBefore = app.PlannedActivityService.RestoreStepCallCount;

        foreach (var request in new[]
                 {
                     new RestoreStepRequest { OperationId = Guid.NewGuid(), Name = "", IsCompleted = true, TargetPosition = 2 },
                     new RestoreStepRequest { OperationId = Guid.NewGuid(), Name = "   ", IsCompleted = true, TargetPosition = 2 },
                     new RestoreStepRequest { OperationId = Guid.NewGuid(), Name = new string('a', 251), IsCompleted = true, TargetPosition = 2 },
                     new RestoreStepRequest { OperationId = Guid.NewGuid(), Name = "Draft outline", IsCompleted = true, TargetPosition = 0 }
                 })
        {
            using var response = await client.PostAsJsonAsync(
                "/api/day-planning/activities/42/steps/restore", request);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            app.PlannedActivityService.RestoreStepCallCount.ShouldBe(callCountBefore);
        }
    }
}
