using Planning.Domain.PlannedActivities;

namespace Planning.Domain.Tests.PlannedActivities;

public class StepPlanShould
{
    [Fact]
    public void StartEmptyForANewPlannedActivity()
    {
        var activity = CreateActivity();

        activity.StepPlan.Steps.ShouldBeEmpty();
    }

    [Fact]
    public void AddStepsInOrderWithoutDuplicateSortOrders()
    {
        var plan = CreateActivity().StepPlan;

        var first = plan.AddStep("Gather notes");
        var second = plan.AddStep("Draft outline");

        first.SortOrder.ShouldBe(1);
        second.SortOrder.ShouldBe(2);
        plan.Steps.Select(step => step.Name).ToArray()
            .ShouldBe(["Gather notes", "Draft outline"]);
    }

    private static PlannedActivity CreateActivity()
    {
        return new PlannedActivity
        {
            UserId = "user-1",
            Name = "Prepare presentation",
            Date = new DateOnly(2026, 12, 1),
            TimeBlockId = 1
        };
    }
}
