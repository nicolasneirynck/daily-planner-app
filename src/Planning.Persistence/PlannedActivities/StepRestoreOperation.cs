using Planning.Domain.Common;

namespace Planning.Persistence.PlannedActivities;

/// <summary>Records the outcome of a step restoration for subsequent requests with the same operation ID.</summary>
public class StepRestoreOperation(int plannedActivityId, Guid operationId, int restoredStepId) : Entity
{
    public int PlannedActivityId { get; private set; } = plannedActivityId;
    public Guid OperationId { get; private set; } = operationId;

    /// <summary>Retains the original ID even if the restored step is later deleted.</summary>
    public int RestoredStepId { get; private set; } = restoredStepId;
}
