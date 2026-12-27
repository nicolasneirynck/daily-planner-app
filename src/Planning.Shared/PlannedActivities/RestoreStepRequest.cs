namespace Planning.Shared.PlannedActivities;

/// <summary>
/// Requests restoration of a deleted step in a planned activity.
/// The restored step receives a new ID.
/// </summary>
public class RestoreStepRequest
{
    /// <summary>
    /// Identifies one restoration within the activity. Reuse this ID on retries only.
    /// A repeated ID returns the current outcome without applying the supplied details again.
    /// </summary>
    public required Guid OperationId { get; set; }

    public required string Name { get; set; }
    public required bool IsCompleted { get; set; }
    /// <summary>
    /// One-based insertion position among the current steps ordered by SortOrder.
    /// Gaps in SortOrder do not count as positions.
    /// </summary>
    public required int TargetPosition { get; set; }
}
