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
    
    /// <summary>
    /// Inserts a step at the requested one-based position in the order of the current steps.
    /// Existing SortOrder values may contain gaps; they are not used as positions.
    /// </summary>
    public PlannedActivityStep InsertStep(string name, bool isCompleted, int targetPosition)
    {
        if (targetPosition < 1 || targetPosition > _steps.Count + 1)
            throw new ArgumentOutOfRangeException(nameof(targetPosition));

        var step = new PlannedActivityStep(name, targetPosition);
        step.SetCompletion(isCompleted);

        var orderedSteps = _steps.OrderBy(item => item.SortOrder).ToList();
        orderedSteps.Insert(targetPosition - 1, step);

        for (var index = 0; index < orderedSteps.Count; index++)
            orderedSteps[index].SetSortOrder(index + 1);

        _steps.Clear();
        _steps.AddRange(orderedSteps);

        return step;
    }

    public void MoveStep(PlannedActivityStep step, int targetPosition)
    {
        if (!_steps.Contains(step))
            throw new ArgumentException("Step does not belong to this plan.", nameof(step));

        if (targetPosition < 1 || targetPosition > _steps.Count)
            throw new ArgumentOutOfRangeException(nameof(targetPosition));

        var orderedSteps = _steps.OrderBy(item => item.SortOrder).ToList();
        var currentIndex = orderedSteps.IndexOf(step);
        var targetIndex = targetPosition - 1;

        if (currentIndex == targetIndex)
            return;

        orderedSteps.RemoveAt(currentIndex);
        orderedSteps.Insert(targetIndex, step);

        for (var index = 0; index < orderedSteps.Count; index++)
            orderedSteps[index].SetSortOrder(index + 1);

        _steps.Clear();
        _steps.AddRange(orderedSteps);
    }
}
