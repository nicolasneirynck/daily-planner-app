using Planning.Services.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class DeleteStep(IPlannedActivityService plannedActivityService)
    : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Delete("/api/day-planning/activities/{activityId}/steps/{stepId}");
        Description(b => b.ClearDefaultProduces(200).Produces(204));
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        var stepId = Route<int>("stepId");
        return plannedActivityService.DeleteStepAsync(activityId, stepId, ct);
    }
}
