using System.Net.Http.Json;
using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;

namespace Planning.Client.DayPlanning;

/// <summary>
/// Sends day-planning operations to the HTTP API and maps responses to client results.
/// </summary>
/// <param name="httpClient">The HTTP client configured for the planning API.</param>
public class DayPlanningApiClient(HttpClient httpClient) : IDayPlanningClient
{
    async Task<ClientResult<DayPlanningResponse>> IDayPlanningClient.GetDayAsync(
        DateOnly date, CancellationToken ctx)
    {
        using var response = await httpClient.GetAsync(
            $"/api/day-planning/{date:yyyy-MM-dd}", ctx);

        return await ApiResponseReader.ReadAsync<DayPlanningResponse>(response, ctx);
    }

    async Task<ClientResult<PlannedActivityDetailsDto>> IDayPlanningClient.GetActivityAsync(
        int activityId, CancellationToken ctx)
    {
        using var response = await httpClient.GetAsync(
            $"/api/day-planning/activities/{activityId}", ctx);

        return await ApiResponseReader.ReadAsync<PlannedActivityDetailsDto>(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult<PlannedActivityStepDto>> IDayPlanningClient.AddStepAsync(
        int activityId,
        AddPlannedActivityStepRequest request,
        CancellationToken ctx)
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/api/day-planning/activities/{activityId}/steps", request, ctx);

        return await ApiResponseReader.ReadAsync<PlannedActivityStepDto>(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult> IDayPlanningClient.SetStepCompletionAsync(
        int activityId, int stepId, bool isCompleted, CancellationToken ctx)
    {
        using var response = await httpClient.PutAsJsonAsync(
            $"/api/day-planning/activities/{activityId}/steps/{stepId}/completion",
            new SetStepCompletionRequest { IsCompleted = isCompleted },
            ctx);

        return await ApiResponseReader.ReadAsync(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult> IDayPlanningClient.MoveStepAsync(
        int activityId, int stepId, int targetPosition, CancellationToken ctx)
    {
        using var response = await httpClient.PutAsJsonAsync(
            $"/api/day-planning/activities/{activityId}/steps/{stepId}/position",
            new MoveStepRequest { TargetPosition = targetPosition },
            ctx);

        return await ApiResponseReader.ReadAsync(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult> IDayPlanningClient.DeleteStepAsync(
        int activityId, int stepId, CancellationToken ctx)
    {
        using var response = await httpClient.DeleteAsync(
            $"/api/day-planning/activities/{activityId}/steps/{stepId}", ctx);

        return await ApiResponseReader.ReadAsync(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult<PlannedActivityStepDto>> IDayPlanningClient.RestoreStepAsync(
        int activityId,
        RestoreStepRequest request,
        CancellationToken ctx)
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/api/day-planning/activities/{activityId}/steps/restore", request, ctx);

        return await ApiResponseReader.ReadAsync<PlannedActivityStepDto>(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult> IDayPlanningClient.CreateActivityAsync(
        CreatePlannedActivityRequest request, CancellationToken ctx)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "/api/day-planning/activities", request, ctx);

        return await ApiResponseReader.ReadAsync(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult> IDayPlanningClient.UpdateActivityAsync(
        int activityId,
        UpdatePlannedActivityRequest request,
        CancellationToken ctx)
    {
        using var response = await httpClient.PutAsJsonAsync(
            $"/api/day-planning/activities/{activityId}", request, ctx);

        return await ApiResponseReader.ReadAsync(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult> IDayPlanningClient.SetActivityCompletionAsync(
        int activityId, bool isCompleted, CancellationToken ctx)
    {
        using var response = await httpClient.PutAsJsonAsync(
            $"/api/day-planning/activities/{activityId}/completion",
            new SetActivityCompletionRequest { IsCompleted = isCompleted },
            ctx);

        return await ApiResponseReader.ReadAsync(response, ctx);
    }

    /// <inheritdoc />
    async Task<ClientResult> IDayPlanningClient.DeletePlannedActivityAsync(
        int plannedActivityId, CancellationToken ctx)
    {
        using var response = await httpClient.DeleteAsync(
            $"/api/day-planning/activities/{plannedActivityId}", ctx);

        return await ApiResponseReader.ReadAsync(response, ctx);
    }

}
