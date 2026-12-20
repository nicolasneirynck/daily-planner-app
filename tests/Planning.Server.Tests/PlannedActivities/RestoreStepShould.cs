using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ardalis.Result;
using Planning.Server.Tests.DayPlanning;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Tests.PlannedActivities;

[Collection("DayPlanningServer")]
public class RestoreStepShould(DayPlanningApp app) : IClassFixture<DayPlanningApp>
{
    [Fact]
    public async Task PassStepDetailsToTheServiceAndReturnCreatedStep()
    {
        var operationId = Guid.NewGuid();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());

        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps/restore",
            new RestoreStepRequest
            {
                OperationId = operationId,
                Name = "Draft outline",
                IsCompleted = true,
                TargetPosition = 2
            });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull().ToString()
            .ShouldBe("/api/day-planning/activities/42/steps/7");
        app.PlannedActivityService.RestoredStepActivityId.ShouldBe(42);
        var request = app.PlannedActivityService.RestoredStep.ShouldNotBeNull();
        request.OperationId.ShouldBe(operationId);
        request.Name.ShouldBe("Draft outline");
        request.IsCompleted.ShouldBeTrue();
        request.TargetPosition.ShouldBe(2);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("id").GetInt32().ShouldBe(7);
        body.RootElement.GetProperty("name").GetString().ShouldBe("Draft outline");
        body.RootElement.GetProperty("sortOrder").GetInt32().ShouldBe(2);
        body.RootElement.GetProperty("isCompleted").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnCurrentStepForRepeatedOperation()
    {
        // Arrange
        var current = new PlannedActivityStepDto
        {
            Id = 7,
            Name = "Draft outline",
            SortOrder = 3,
            IsCompleted = false
        };

        // Act
        using var response = await PostRestoreWithResultAsync(Result.Success(current));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Location.ShouldBeNull();
        var step = await response.Content.ReadFromJsonAsync<PlannedActivityStepDto>();
        step.ShouldNotBeNull();
        (step.Id, step.Name, step.SortOrder, step.IsCompleted)
            .ShouldBe((7, "Draft outline", 3, false));
    }

    [Fact]
    public async Task ReturnNotFoundWhenRestoredStepWasDeleted()
    {
        // Act
        using var response = await PostRestoreWithResultAsync(Result.NotFound("The restored step was deleted."));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("status").GetInt32().ShouldBe(404);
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
    public async Task RejectMissingOperationId()
    {
        // Arrange
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());
        var callCountBefore = app.PlannedActivityService.RestoreStepCallCount;

        // Act
        using var response = await client.PostAsJsonAsync(
            "/api/day-planning/activities/42/steps/restore",
            new { Name = "Draft outline", IsCompleted = true, TargetPosition = 2 });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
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
                     new RestoreStepRequest { OperationId = Guid.Empty, Name = "Draft outline", IsCompleted = true, TargetPosition = 2 },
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

    private async Task<HttpResponseMessage> PostRestoreWithResultAsync(Result<PlannedActivityStepDto> result)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(
            TestAuthHandler.UserIdHeader, Guid.NewGuid().ToString());
        app.PlannedActivityService.RestoreStepResult = result;
        try
        {
            return await client.PostAsJsonAsync("/api/day-planning/activities/42/steps/restore",
                new RestoreStepRequest
                {
                    OperationId = Guid.NewGuid(),
                    Name = "Draft outline",
                    IsCompleted = true,
                    TargetPosition = 2
                });
        }
        finally
        {
            app.PlannedActivityService.RestoreStepResult = null;
        }
    }
}
