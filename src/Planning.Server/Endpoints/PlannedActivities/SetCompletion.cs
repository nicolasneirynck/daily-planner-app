using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public class SetCompletion(IPlannedActivityService plannedActivityService)
    : Endpoint<SetActivityCompletionRequest, Result>
{
    public override void Configure()
    {
        Put("/api/day-planning/activities/{activityId}/completion");
        Description(b => b.ClearDefaultProduces(200).Produces(204));
    }

    public override Task<Result> ExecuteAsync(
        SetActivityCompletionRequest request, CancellationToken ct)
    {
        var activityId = Route<int>("activityId");
        return plannedActivityService.SetActivityCompletionAsync(
            activityId, request.IsCompleted, ct);
    }
}
