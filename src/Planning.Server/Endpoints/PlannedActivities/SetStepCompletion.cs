using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class SetStepCompletion(IPlannedActivityService plannedActivityService)
    : Endpoint<SetStepCompletionRequest, Result>
{
    public override void Configure()
    {
        Put("/api/day-planning/activities/{activityId}/steps/{stepId}/completion");
        Description(b => b.ClearDefaultProduces(200).Produces(204));
    }

    public override Task<Result> ExecuteAsync(SetStepCompletionRequest request, CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        var stepId = Route<int>("stepId");
        return plannedActivityService.SetStepCompletionAsync(
            activityId, stepId, request.IsCompleted, ct);
    }
}
