using Planning.Domain.PlannedActivities;

namespace Planning.Domain.Tests.PlannedActivities;

public class PlannedActivityStepShould
{
    [Fact]
    public void AcceptANameOf250Characters()
    {
        var name = new string('a', 250);

        var step = new PlannedActivityStep
        {
            PlannedActivityId = 1,
            Name = name
        };

        step.Name.ShouldBe(name);
    }

    [Fact]
    public void RejectANameLongerThan250Characters()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new PlannedActivityStep
        {
            PlannedActivityId = 1,
            Name = new string('a', 251)
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectANameWithoutContent(string? name)
    {
        Should.Throw<ArgumentException>(() => new PlannedActivityStep
        {
            PlannedActivityId = 1,
            Name = name!
        });
    }
}
