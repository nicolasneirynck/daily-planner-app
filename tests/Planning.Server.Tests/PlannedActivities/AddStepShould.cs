using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Planning.Server.Tests.DayPlanning;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class AddStepShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        using var client = app.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps",
            new AddPlannedActivityStepRequest { Name = "Gather notes" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ReturnAValidationErrorWhenNameIsMissing(string? name)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps",
            new AddPlannedActivityStepRequest { Name = name! });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync())
            .ShouldContain("Step name is required.");
    }

    [Fact]
    public async Task ReturnAValidationErrorWhenNameIsTooLong()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps",
            new AddPlannedActivityStepRequest { Name = new string('a', 251) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync())
            .ShouldContain("Step name must be 250 characters or fewer.");
    }

    [Fact]
    public async Task ReturnTheCreatedStep()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps",
            new AddPlannedActivityStepRequest { Name = "Gather notes" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location?.ToString()
            .ShouldBe("/api/day-planning/activities/42/steps/7");
        app.PlannedActivityService.AddedStepActivityId.ShouldBe(42);
        app.PlannedActivityService.AddedStep?.Name.ShouldBe("Gather notes");

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("id").GetInt32().ShouldBe(7);
        body.RootElement.GetProperty("name").GetString().ShouldBe("Gather notes");
        body.RootElement.GetProperty("sortOrder").GetInt32().ShouldBe(1);
    }
}
