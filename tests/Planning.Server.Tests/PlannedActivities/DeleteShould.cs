using System.Net;
using Planning.Server.Tests.DayPlanning;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class DeleteShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Fact]
    public async Task PassPlannedActivityIdToTheService()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.DeleteAsync(
            "/api/day-planning/activities/42");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        response.Content.Headers.ContentType.ShouldBeNull();
        app.PlannedActivityService.DeletedPlannedActivityId.ShouldBe(42);
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        using var client = app.CreateClient();

        using var response = await client.DeleteAsync(
            "/api/day-planning/activities/42");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
