using Planning.Shared.PlannedActivities;

namespace Planning.Services.PlannedActivities;

public interface IPlannedActivityService
{
    Task<Result<PlannedActivityDetailsDto>> GetActivityAsync(
        int activityId, CancellationToken ctx = default);

    Task<Result<PlannedActivityStepDto>> AddStepAsync(
        int activityId, AddPlannedActivityStepRequest request,
        CancellationToken ctx = default);

    Task<Result<PlannedActivityStepDto>> RestoreStepAsync(
        int activityId, RestoreStepRequest request,
        CancellationToken ctx = default);

    Task<Result<PlannedActivityDto>> CreateActivityAsync(
        CreatePlannedActivityRequest request, CancellationToken ctx = default);

    Task<Result> UpdateActivityAsync(
        int activityId, UpdatePlannedActivityRequest request, CancellationToken ctx = default);

    Task<Result> SetActivityCompletionAsync(
        int activityId, bool isCompleted, CancellationToken ctx = default);

    Task<Result> SetStepCompletionAsync(
        int activityId, int stepId, bool isCompleted, CancellationToken ctx = default);

    Task<Result> MoveStepAsync(
        int activityId, int stepId, int targetPosition, CancellationToken ctx = default);

    Task<Result> DeleteStepAsync(
        int activityId, int stepId, CancellationToken ctx = default);

    Task<Result> DeletePlannedActivityAsync(
        int plannedActivityId, CancellationToken ctx = default);
}
