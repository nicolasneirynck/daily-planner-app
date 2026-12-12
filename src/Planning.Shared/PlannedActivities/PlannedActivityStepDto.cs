namespace Planning.Shared.PlannedActivities;

public class PlannedActivityStepDto
{
    public required int Id { get; set; }
    public required string Name { get; set; }
    public required int SortOrder { get; set; }
    public bool IsCompleted { get; set; }
}
