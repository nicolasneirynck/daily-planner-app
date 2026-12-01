using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class Update(IPlannedActivityService plannedActivityService)
    : Endpoint<UpdatePlannedActivityRequest, Result>
{
    public override void Configure()
    {
        Put("/api/day-planning/activities/{activityId}");
        Description(b => b.ClearDefaultProduces(200).Produces(204));
    }

    public override Task<Result> ExecuteAsync(
        UpdatePlannedActivityRequest request, CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        return plannedActivityService.UpdateActivityAsync(activityId, request, ct);
    }
}
