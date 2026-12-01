namespace Planning.Domain.PlannedActivities;

public static class StepRules
{
    public const int MaxNameLength = 250;
    public const string NameRequiredMessage = "Step name is required.";
    public const string NameTooLongMessage =
        "Step name must be 250 characters or fewer.";
}
