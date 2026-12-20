using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class RestoreStep(IPlannedActivityService plannedActivityService)
    : Endpoint<RestoreStepRequest, Result<PlannedActivityStepDto>>
{
    public override void Configure()
    {
        Post("/api/day-planning/activities/{activityId}/steps/restore");

        Description(b => b.ClearDefaultProduces(200)
            .Produces<PlannedActivityStepDto>(200)
            .Produces<PlannedActivityStepDto>(201));

        Summary(s => s.ResponseHeaders.Add(new ResponseHeader(201, "Location")
        {
            Description = "URI of the restored planned activity step."
        }));
    }

    public override async Task<Result<PlannedActivityStepDto>> ExecuteAsync(
        RestoreStepRequest request, CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        var result = await plannedActivityService.RestoreStepAsync(activityId, request, ct);
        if (result.Status != ResultStatus.Created)
            return result;

        return Result.Created(result.Value,
            $"/api/day-planning/activities/{activityId}/steps/{result.Value.Id}");
    }
}
