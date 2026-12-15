using System.Net;
using Planning.Server.Tests.DayPlanning;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class DeleteStepShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Fact]
    public async Task PassActivityAndStepIdsToTheService()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.DeleteAsync(
            "/api/day-planning/activities/42/steps/7");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        response.Content.Headers.ContentType.ShouldBeNull();
        app.PlannedActivityService.DeletedStepActivityId.ShouldBe(42);
        app.PlannedActivityService.DeletedStepId.ShouldBe(7);
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        using var client = app.CreateClient();

        using var response = await client.DeleteAsync(
            "/api/day-planning/activities/42/steps/7");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
