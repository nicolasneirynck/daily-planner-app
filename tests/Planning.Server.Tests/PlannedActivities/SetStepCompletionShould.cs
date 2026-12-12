using System.Net;
using System.Net.Http.Json;
using Planning.Server.Tests.DayPlanning;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class SetStepCompletionShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PassActivityAndStepIdsAndCompletionStatusToTheService(bool isCompleted)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PutAsJsonAsync(
            "/api/day-planning/activities/42/steps/7/completion",
            new { isCompleted });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        response.Content.Headers.ContentType.ShouldBeNull();
        
        app.PlannedActivityService.CompletionStepActivityId.ShouldBe(42);
        app.PlannedActivityService.CompletionStepId.ShouldBe(7);
        app.PlannedActivityService.UpdatedStepIsCompleted.ShouldBe(isCompleted);
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        using var client = app.CreateClient();

        using var response = await client.PutAsJsonAsync(
            "/api/day-planning/activities/42/steps/7/completion",
            new { isCompleted = true });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
