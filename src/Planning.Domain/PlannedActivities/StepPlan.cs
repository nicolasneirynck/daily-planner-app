namespace Planning.Domain.PlannedActivities;

public class StepPlan
{
    private readonly List<PlannedActivityStep> _steps;

    internal StepPlan(List<PlannedActivityStep> steps)
    {
        _steps = steps;
    }

    public IReadOnlyList<PlannedActivityStep> Steps => _steps.AsReadOnly();

    public PlannedActivityStep AddStep(string name)
    {
        var nextSortOrder = _steps.Count == 0
            ? 1
            : _steps.Max(step => step.SortOrder) + 1;

        var step = new PlannedActivityStep(name, nextSortOrder);
        _steps.Add(step);

        return step;
    }
}
