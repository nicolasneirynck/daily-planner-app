using Planning.Services.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class DeletePlannedActivity(IPlannedActivityService plannedActivityService)
    : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Delete("/api/day-planning/activities/{plannedActivityId}");
        Description(b => b.ClearDefaultProduces(200).Produces(204));
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
    {
        var plannedActivityId = Route<int>("plannedActivityId");
        return plannedActivityService.DeletePlannedActivityAsync(
            plannedActivityId, ct);
    }
}
