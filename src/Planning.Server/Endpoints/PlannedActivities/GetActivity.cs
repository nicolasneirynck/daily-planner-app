using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class GetActivity(IPlannedActivityService plannedActivityService)
    : EndpointWithoutRequest<Result<PlannedActivityDetailsDto>>
{
    public override void Configure()
    {
        Get("/api/day-planning/activities/{activityId}");
        Description(b => b.ClearDefaultProduces(200)
            .Produces<PlannedActivityDetailsDto>(200));
    }

    public override Task<Result<PlannedActivityDetailsDto>> ExecuteAsync(
        CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        return plannedActivityService.GetActivityAsync(activityId, ct);
    }
}
