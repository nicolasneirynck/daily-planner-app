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

    [Fact]
    public void InsertStepAtRequestedPositionAndPreserveExistingSteps()
    {
        var plan = CreateActivity().StepPlan;
        var first = plan.AddStep("Gather notes");
        var last = plan.AddStep("Present slides");
        last.SetCompletion(true);

        var restored = plan.InsertStep("Draft outline", true, 2);

        plan.Steps.ToArray().ShouldBe([first, restored, last]);
        plan.Steps.Select(step => (step.Name, step.SortOrder, step.IsCompleted))
            .ToArray()
            .ShouldBe([
                ("Gather notes", 1, false),
                ("Draft outline", 2, true),
                ("Present slides", 3, true)
            ]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void RejectInvalidInsertPositionWithoutChangingPlan(int targetPosition)
    {
        var plan = CreateActivity().StepPlan;
        var existing = plan.AddStep("Gather notes");

        Should.Throw<ArgumentOutOfRangeException>(() =>
            plan.InsertStep("Draft outline", true, targetPosition));

        plan.Steps.ToArray().ShouldBe([existing]);
        existing.SortOrder.ShouldBe(1);
        existing.IsCompleted.ShouldBeFalse();
    }

    [Fact]
    public void MoveStepForwardAndShiftInterveningSteps()
    {
        var plan = CreateActivity().StepPlan;
        var first = plan.AddStep("Gather notes");
        var second = plan.AddStep("Draft outline");
        var third = plan.AddStep("Present slides");

        plan.MoveStep(first, 3);

        plan.Steps.ToArray().ShouldBe([second, third, first]);
        plan.Steps.Select(step => step.SortOrder).ToArray().ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void MoveStepBackwardAndPreserveStepDetails()
    {
        var plan = CreateActivity().StepPlan;
        var first = plan.AddStep("Gather notes");
        var second = plan.AddStep("Draft outline");
        var third = plan.AddStep("Present slides");
        first.SetCompletion(true);
        third.SetCompletion(true);

        plan.MoveStep(third, 1);

        plan.Steps.ToArray().ShouldBe([third, first, second]);
        plan.Steps.Select(step => step.SortOrder).ToArray().ShouldBe([1, 2, 3]);
        plan.Steps.Select(step => (step.Name, step.IsCompleted)).ToArray()
            .ShouldBe([
                ("Present slides", true),
                ("Gather notes", true),
                ("Draft outline", false)
            ]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void RejectAnInvalidTargetPosition(int targetPosition)
    {
        var plan = CreateActivity().StepPlan;
        var first = plan.AddStep("Gather notes");
        var second = plan.AddStep("Draft outline");

        Should.Throw<ArgumentOutOfRangeException>(() =>
            plan.MoveStep(first, targetPosition));

        plan.Steps.ToArray().ShouldBe([first, second]);
        plan.Steps.Select(step => step.SortOrder).ToArray().ShouldBe([1, 2]);
    }

    [Fact]
    public void RejectAStepOutsideThePlan()
    {
        var plan = CreateActivity().StepPlan;
        var first = plan.AddStep("Gather notes");
        var otherStep = CreateActivity().StepPlan.AddStep("Private step");

        Should.Throw<ArgumentException>(() => plan.MoveStep(otherStep, 1));

        plan.Steps.ToArray().ShouldBe([first]);
        first.SortOrder.ShouldBe(1);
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
