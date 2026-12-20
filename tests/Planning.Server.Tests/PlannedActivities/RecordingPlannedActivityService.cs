using Ardalis.Result;
using Planning.Services.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Tests.PlannedActivities;

public sealed class RecordingPlannedActivityService : IPlannedActivityService
{
    public int? RequestedActivityId { get; private set; }
    public Func<int, Result<PlannedActivityDetailsDto>>? GetActivityOverride { get; set; }

    public int? AddedStepActivityId { get; private set; }
    public AddPlannedActivityStepRequest? AddedStep { get; private set; }

    public int? RestoredStepActivityId { get; private set; }
    public RestoreStepRequest? RestoredStep { get; private set; }
    public int RestoreStepCallCount { get; private set; }
    public Result<PlannedActivityStepDto>? RestoreStepResult { get; set; }

    public CreatePlannedActivityRequest? CreatedActivity { get; private set; }
    public Func<CreatePlannedActivityRequest, Result<PlannedActivityDto>>? CreateActivityOverride { get; set; }

    public int? EditedActivityId { get; private set; }
    public UpdatePlannedActivityRequest? EditedActivityRequest { get; private set; }

    public int? CompletionActivityId { get; private set; }
    public bool? UpdatedIsCompleted { get; private set; }

    public int? CompletionStepActivityId { get; private set; }
    public int? CompletionStepId { get; private set; }
    public bool? UpdatedStepIsCompleted { get; private set; }

    public int? MovedStepActivityId { get; private set; }
    public int? MovedStepId { get; private set; }
    public int? MovedStepTargetPosition { get; private set; }

    public int? DeletedStepActivityId { get; private set; }
    public int? DeletedStepId { get; private set; }

    public int? DeletedPlannedActivityId { get; private set; }

    public Task<Result<PlannedActivityDetailsDto>> GetActivityAsync(
        int activityId, CancellationToken ctx = default)
    {
        RequestedActivityId = activityId;
        return Task.FromResult(
            GetActivityOverride?.Invoke(activityId) ?? Result.Success(
                new PlannedActivityDetailsDto
                {
                    Id = activityId,
                    Name = "Prepare presentation",
                    Description = "Bring the slides",
                    Date = new DateOnly(2026, 11, 24),
                    TimeBlockId = 3,
                    TimeBlockName = "Afternoon",
                    StartTime = new TimeOnly(13, 0),
                    EndTime = new TimeOnly(16, 0),
                    IsImportant = true,
                    IsCompleted = false
                }));
    }

    public Task<Result<PlannedActivityStepDto>> AddStepAsync(
        int activityId, AddPlannedActivityStepRequest request,
        CancellationToken ctx = default)
    {
        AddedStepActivityId = activityId;
        AddedStep = request;

        return Task.FromResult(Result.Success(
            new PlannedActivityStepDto
            {
                Id = 7,
                Name = request.Name,
                SortOrder = 1
            }));
    }

    public Task<Result<PlannedActivityStepDto>> RestoreStepAsync(
        int activityId, RestoreStepRequest request, CancellationToken ctx = default)
    {
        RestoredStepActivityId = activityId;
        RestoredStep = request;
        RestoreStepCallCount++;

        return Task.FromResult(RestoreStepResult ?? Result.Created(new PlannedActivityStepDto
        {
            Id = 7,
            Name = request.Name,
            SortOrder = request.TargetPosition,
            IsCompleted = request.IsCompleted
        }));
    }

    public Task<Result<PlannedActivityDto>> CreateActivityAsync(
        CreatePlannedActivityRequest request, CancellationToken ctx = default)
    {
        CreatedActivity = request;
        return Task.FromResult(
            CreateActivityOverride?.Invoke(request) ?? Result.Success(
                new PlannedActivityDto
                {
                    Id = 42,
                    Name = request.Name,
                    Description = request.Description,
                    IsCompleted = false,
                    IsImportant = request.IsImportant
                }));
    }

    public Task<Result> UpdateActivityAsync(
        int activityId, UpdatePlannedActivityRequest request,
        CancellationToken ctx = default)
    {
        EditedActivityId = activityId;
        EditedActivityRequest = request;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> SetActivityCompletionAsync(
        int activityId, bool isCompleted, CancellationToken ctx = default)
    {
        CompletionActivityId = activityId;
        UpdatedIsCompleted = isCompleted;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> SetStepCompletionAsync(
        int activityId, int stepId, bool isCompleted, CancellationToken ctx = default)
    {
        CompletionStepActivityId = activityId;
        CompletionStepId = stepId;
        UpdatedStepIsCompleted = isCompleted;
        
        return Task.FromResult(Result.Success());
    }

    public Task<Result> MoveStepAsync(
        int activityId, int stepId, int targetPosition, CancellationToken ctx = default)
    {
        MovedStepActivityId = activityId;
        MovedStepId = stepId;
        MovedStepTargetPosition = targetPosition;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> DeleteStepAsync(
        int activityId, int stepId, CancellationToken ctx = default)
    {
        DeletedStepActivityId = activityId;
        DeletedStepId = stepId;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> DeletePlannedActivityAsync(
        int plannedActivityId, CancellationToken ctx = default)
    {
        DeletedPlannedActivityId = plannedActivityId;
        return Task.FromResult(Result.Success());
    }
}
