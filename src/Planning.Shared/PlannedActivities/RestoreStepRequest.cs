namespace Planning.Shared.PlannedActivities;

public class RestoreStepRequest
{
    public required string Name { get; set; }
    public required bool IsCompleted { get; set; }
    /// <summary>
    /// One-based insertion position among the current steps ordered by SortOrder.
    /// Gaps in SortOrder do not count as positions.
    /// </summary>
    public required int TargetPosition { get; set; }
}
