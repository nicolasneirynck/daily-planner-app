using System.Net;
using System.Text.Json;
using Ardalis.Result;
using Planning.Server.Tests.DayPlanning;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class GetActivityShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Fact]
    public async Task ReturnActivityDetails()
    {
        app.PlannedActivityService.GetActivityOverride = null;

        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.GetAsync(
            "/api/day-planning/activities/42");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(
            "application/json");
        app.PlannedActivityService.RequestedActivityId.ShouldBe(42);

        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = body.RootElement;
        root.GetProperty("id").GetInt32().ShouldBe(42);
        root.GetProperty("name").GetString().ShouldBe("Prepare presentation");
        root.GetProperty("description").GetString().ShouldBe("Bring the slides");
        root.GetProperty("date").GetString().ShouldBe("2026-11-24");
        root.GetProperty("timeBlockId").GetInt32().ShouldBe(3);
        root.GetProperty("timeBlockName").GetString().ShouldBe("Afternoon");
        root.GetProperty("startTime").GetString().ShouldBe("13:00:00");
        root.GetProperty("endTime").GetString().ShouldBe("16:00:00");
        root.GetProperty("isImportant").GetBoolean().ShouldBeTrue();
        root.GetProperty("isCompleted").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnStepsInActivityDetails()
    {
        app.PlannedActivityService.GetActivityOverride = activityId => Result.Success(
            new PlannedActivityDetailsDto
            {
                Id = activityId,
                Name = "Prepare presentation",
                Date = new DateOnly(2026, 12, 1),
                TimeBlockId = 3,
                TimeBlockName = "Afternoon",
                StartTime = new TimeOnly(13, 0),
                EndTime = new TimeOnly(16, 0),
                Steps =
                [
                    new PlannedActivityStepDto { Id = 7, Name = "Gather notes", SortOrder = 1, IsCompleted = true },
                    new PlannedActivityStepDto { Id = 8, Name = "Draft outline", SortOrder = 2 }
                ]
            });

        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.GetAsync("/api/day-planning/activities/42");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var steps = body.RootElement.GetProperty("steps");
        steps.GetArrayLength().ShouldBe(2);
        steps[0].GetProperty("name").GetString().ShouldBe("Gather notes");
        steps[0].GetProperty("isCompleted").GetBoolean().ShouldBeTrue();
        steps[1].GetProperty("name").GetString().ShouldBe("Draft outline");
        steps[1].GetProperty("isCompleted").GetBoolean().ShouldBeFalse();
        app.PlannedActivityService.GetActivityOverride = null;
    }

    [Fact]
    public async Task ReturnNotFoundWhenTheServiceCannotFindTheActivity()
    {
        app.PlannedActivityService.GetActivityOverride = _ =>
            Result<Planning.Shared.PlannedActivities.PlannedActivityDetailsDto>
                .NotFound();

        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.GetAsync(
            "/api/day-planning/activities/42");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RejectAnUnauthenticatedUser()
    {
        using var client = app.CreateClient();

        using var response = await client.GetAsync(
            "/api/day-planning/activities/42");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
