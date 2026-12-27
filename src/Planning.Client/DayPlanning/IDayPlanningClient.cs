using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;

namespace Planning.Client.DayPlanning;

/// <summary>
/// Defines client operations for loading and changing the day plan.
/// </summary>
public interface IDayPlanningClient
{
    Task<ClientResult<DayPlanningResponse>> GetDayAsync(DateOnly date, CancellationToken ctx = default);

    Task<ClientResult<PlannedActivityDetailsDto>> GetActivityAsync(
        int activityId, CancellationToken ctx = default);

    /// <summary>
    /// Adds a step to a planned activity and returns the saved step, including its assigned ID and order.
    /// </summary>
    /// <param name="activityId">The planned activity that receives the step.</param>
    /// <param name="request">The new step's name.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult<PlannedActivityStepDto>> AddStepAsync(
        int activityId,
        AddPlannedActivityStepRequest request,
        CancellationToken ctx = default);

    /// <summary>
    /// Persists the requested completion state of a single step immediately.
    /// </summary>
    /// <param name="activityId">The planned activity that owns the step.</param>
    /// <param name="stepId">The step whose completion state is changing.</param>
    /// <param name="isCompleted">The requested state: <see langword="true"/> for completed, <see langword="false"/> for incomplete.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult> SetStepCompletionAsync(
        int activityId, int stepId, bool isCompleted, CancellationToken ctx = default);

    /// <summary>
    /// Moves a step to a one-based position in its planned activity.
    /// </summary>
    Task<ClientResult> MoveStepAsync(
        int activityId, int stepId, int targetPosition, CancellationToken ctx = default);

    /// <summary>
    /// Removes one step from a planned activity.
    /// </summary>
    /// <param name="activityId">The planned activity that owns the step.</param>
    /// <param name="stepId">The step to remove.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult> DeleteStepAsync(
        int activityId, int stepId, CancellationToken ctx = default);

    /// <summary>
    /// Restores a deleted step at its one-based position and returns the saved step with its new ID.
    /// </summary>
    /// <param name="activityId">The planned activity that receives the restored step.</param>
    /// <param name="request">The original name, completion state and visible position in the ordered list.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult<PlannedActivityStepDto>> RestoreStepAsync(
        int activityId,
        RestoreStepRequest request,
        CancellationToken ctx = default);

    /// <summary>
    /// Creates a planned activity from the supplied details.
    /// </summary>
    /// <param name="request">The activity details to save.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult> CreateActivityAsync(CreatePlannedActivityRequest request, CancellationToken ctx = default);

    /// <summary>
    /// Updates the details of an existing planned activity.
    /// </summary>
    /// <param name="activityId">The planned activity to update.</param>
    /// <param name="request">The replacement activity details.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult> UpdateActivityAsync(
        int activityId,
        UpdatePlannedActivityRequest request,
        CancellationToken ctx = default);

    /// <summary>
    /// Persists the requested completion state of a planned activity.
    /// </summary>
    /// <param name="activityId">The planned activity whose completion state is changing.</param>
    /// <param name="isCompleted">The requested completion state.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult> SetActivityCompletionAsync(int activityId, bool isCompleted, CancellationToken ctx = default);

    /// <summary>
    /// Removes a planned activity from the day plan.
    /// </summary>
    /// <param name="plannedActivityId">The planned activity to remove.</param>
    /// <param name="ctx">Cancels the HTTP request.</param>
    Task<ClientResult> DeletePlannedActivityAsync(int plannedActivityId, CancellationToken ctx = default);
}
