using System.Net;
using System.Net.Http.Json;
using Planning.Server.Tests.DayPlanning;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class MoveStepShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Fact]
    public async Task PassActivityStepAndTargetPositionToTheService()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PutAsJsonAsync(
            "/api/day-planning/activities/42/steps/7/position",
            new { targetPosition = 2 });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        response.Content.Headers.ContentType.ShouldBeNull();

        app.PlannedActivityService.MovedStepActivityId.ShouldBe(42);
        app.PlannedActivityService.MovedStepId.ShouldBe(7);
        app.PlannedActivityService.MovedStepTargetPosition.ShouldBe(2);
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        using var client = app.CreateClient();

        using var response = await client.PutAsJsonAsync(
            "/api/day-planning/activities/42/steps/7/position",
            new { targetPosition = 2 });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task RejectANonPositiveTargetPosition(int targetPosition)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PutAsJsonAsync(
            "/api/day-planning/activities/42/steps/7/position",
            new { targetPosition });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
