namespace Planning.Domain.PlannedActivities;

public class PlannedActivityStep : Entity
{
    // internal is voor code binnen het domeinproject
    internal PlannedActivityStep(string name, int sortOrder)
    {
        Name = name;
        SortOrder = sortOrder;
    }

    public int PlannedActivityId { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsCompleted { get; private set; }

    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        set
        {
            var name = Guard.Against.NullOrWhiteSpace(value);
            if (name.Length > StepRules.MaxNameLength)
                throw new ArgumentOutOfRangeException(
                    nameof(Name), StepRules.NameTooLongMessage);

            _name = name;
        }
    }

    public void SetCompletion(bool isCompleted)
    {
        IsCompleted = isCompleted;
    }

    internal void SetSortOrder(int sortOrder)
    {
        SortOrder = sortOrder;
    }
}
