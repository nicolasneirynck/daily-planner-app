namespace Planning.Domain.PlannedActivities;

public class PlannedActivityStep : Entity
{
    public required int PlannedActivityId { get; init; }
    public required string Name { get; set; }
}
