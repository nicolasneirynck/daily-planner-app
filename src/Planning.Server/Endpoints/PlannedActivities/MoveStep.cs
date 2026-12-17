using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class MoveStep(IPlannedActivityService plannedActivityService)
    : Endpoint<MoveStepRequest, Result>
{
    public override void Configure()
    {
        Put("/api/day-planning/activities/{activityId}/steps/{stepId}/position");
        Description(b => b.ClearDefaultProduces(200).Produces(204));
    }

    public override Task<Result> ExecuteAsync(MoveStepRequest request, CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        var stepId = Route<int>("stepId");
        return plannedActivityService.MoveStepAsync(
            activityId, stepId, request.TargetPosition, ct);
    }
}
