using Planning.Domain.PlannedActivities;

namespace Planning.Domain.Tests.PlannedActivities;

public class PlannedActivityStepShould
{
    [Fact]
    public void AcceptANameOf250Characters()
    {
        var name = new string('a', 250);

        var step = CreateActivity().StepPlan.AddStep(name);

        step.Name.ShouldBe(name);
    }

    [Fact]
    public void RejectANameLongerThan250Characters()
    {
        var plan = CreateActivity().StepPlan;

        Should.Throw<ArgumentOutOfRangeException>(() =>
            plan.AddStep(new string('a', 251)));
        plan.Steps.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectANameWithoutContent(string? name)
    {
        var plan = CreateActivity().StepPlan;

        Should.Throw<ArgumentException>(() => plan.AddStep(name!));
        plan.Steps.ShouldBeEmpty();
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
