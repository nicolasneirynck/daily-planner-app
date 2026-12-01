using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class AddStep(IPlannedActivityService plannedActivityService)
    : Endpoint<AddPlannedActivityStepRequest, Result<PlannedActivityStepDto>>
{
    public override void Configure()
    {
        Post("/api/day-planning/activities/{activityId}/steps");
        
        Description(b => b.ClearDefaultProduces(200)
            .Produces<PlannedActivityStepDto>(201));
        
        Summary(s => s.ResponseHeaders.Add(new ResponseHeader(201, "Location")
        {
            Description = "URI of the created planned activity step."
        }));
    }

    // FastEndpoints koppelt de validator aan het requesttype AddPlannedActivityStepRequest.
    // Bij een validatiefout geeft het een foutrespons terug en wordt ExecuteAsync niet aangeroepen.
    public override async Task<Result<PlannedActivityStepDto>> ExecuteAsync(
        AddPlannedActivityStepRequest request, CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        var result = await plannedActivityService.AddStepAsync(activityId, request, ct);
        if (result.Status != ResultStatus.Ok)
            return result;

        return Result.Created(result.Value,
            $"/api/day-planning/activities/{activityId}/steps/{result.Value.Id}");
    }
}
