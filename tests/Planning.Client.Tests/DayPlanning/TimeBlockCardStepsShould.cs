using System.Net;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;
using Shouldly;

namespace Planning.Client.Tests.DayPlanning;

public class TimeBlockCardStepsShould : BunitContext
{
    [Fact]
    public void ShowStepCountOnlyForActivitiesWithSteps()
    {
        // Arrange
        var client = RegisterClient();
        var block = MorningBlock(
            new PlannedActivityDto { Id = 101, Name = "Clean the kitchen", StepCount = 2 },
            new PlannedActivityDto { Id = 102, Name = "Read a book", StepCount = 0 });

        // Act
        var cut = Render<TimeBlockCard>(parameters => parameters
            .Add(card => card.Block, block)
            .Add(card => card.SelectedDate, DateOnly.FromDateTime(DateTime.Today)));

        // Assert
        var rows = cut.FindAll("[data-testid='planned-activity-row']");
        rows[0].QuerySelectorAll("[data-testid='day-planning-step-plan-toggle']").Length.ShouldBe(1);
        rows[1].QuerySelectorAll("[data-testid='day-planning-step-plan-toggle']").ShouldBeEmpty();

        var toggle = cut.Find("[data-testid='day-planning-step-plan-toggle']");
        toggle.TextContent.Trim().ShouldBe("2 stappen");
        toggle.GetAttribute("aria-expanded").ShouldBe("false");
        cut.Find("[data-testid='day-planning-step-plan-panel']")
            .HasAttribute("hidden").ShouldBeTrue();
        _ = client.DidNotReceive().GetActivityAsync(
            Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ExpandStepsInSortOrderAndCollapseAgain()
    {
        // Arrange
        var client = RegisterClient();
        client.GetActivityAsync(101, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(SuccessfulDetails(
                new PlannedActivityStepDto { Id = 12, Name = "Sweep the floor", SortOrder = 2 },
                new PlannedActivityStepDto { Id = 11, Name = "Clear the counter", SortOrder = 1 })));
        var cut = Render<TimeBlockCard>(parameters => parameters
            .Add(card => card.Block, MorningBlock(
                new PlannedActivityDto { Id = 101, Name = "Clean the kitchen", StepCount = 2 }))
            .Add(card => card.SelectedDate, DateOnly.FromDateTime(DateTime.Today)));
        var toggle = cut.Find("[data-testid='day-planning-step-plan-toggle']");

        // Act
        toggle.Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            var expandedToggle = cut.Find("[data-testid='day-planning-step-plan-toggle']");
            expandedToggle.GetAttribute("aria-expanded").ShouldBe("true");
            expandedToggle.TextContent.Trim().ShouldBe("2 stappen");
            var panel = cut.Find("[data-testid='day-planning-step-plan-panel']");
            panel.HasAttribute("hidden").ShouldBeFalse();
            panel.QuerySelectorAll("[data-testid='day-planning-step-plan-step-name']")
                .Select(item => item.TextContent.Trim())
                .ShouldBe(["Clear the counter", "Sweep the floor"]);
            _ = client.Received(1).GetActivityAsync(101, Arg.Any<CancellationToken>());
        });

        // Act
        cut.Find("[data-testid='day-planning-step-plan-toggle']").Click();

        // Assert
        var collapsedToggle = cut.Find("[data-testid='day-planning-step-plan-toggle']");
        collapsedToggle.GetAttribute("aria-expanded").ShouldBe("false");
        cut.Find("[data-testid='day-planning-step-plan-panel']")
            .HasAttribute("hidden").ShouldBeTrue();
    }

    [Fact]
    public void ShowLoadErrorAndRetrySteps()
    {
        // Arrange
        var client = RegisterClient();
        var attempts = 0;
        client.GetActivityAsync(101, Arg.Any<CancellationToken>())
            .Returns(_ => ++attempts == 1
                ? Task.FromResult(new ClientResult<PlannedActivityDetailsDto>(
                    HttpStatusCode.InternalServerError, null))
                : Task.FromResult(SuccessfulDetails(
                    new PlannedActivityStepDto { Id = 11, Name = "Clear the counter", SortOrder = 1 })));
        var cut = Render<TimeBlockCard>(parameters => parameters
            .Add(card => card.Block, MorningBlock(
                new PlannedActivityDto { Id = 101, Name = "Clean the kitchen", StepCount = 1 }))
            .Add(card => card.SelectedDate, DateOnly.FromDateTime(DateTime.Today)));

        // Act
        cut.Find("[data-testid='day-planning-step-plan-toggle']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='day-planning-step-plan-error']")
                .GetAttribute("role").ShouldBe("alert");
            cut.Find("[data-testid='day-planning-step-plan-error']").TextContent
                .ShouldContain("Stappen laden is niet gelukt");
            cut.Find("[data-testid='day-planning-step-plan-retry']").TextContent
                .ShouldContain("Opnieuw proberen");
        });

        // Act
        cut.Find("[data-testid='day-planning-step-plan-retry']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='day-planning-step-plan-step-name']").TextContent
                .ShouldContain("Clear the counter");
            cut.FindAll("[data-testid='day-planning-step-plan-error']").ShouldBeEmpty();
            _ = client.Received(2).GetActivityAsync(101, Arg.Any<CancellationToken>());
        });
    }

    private IDayPlanningClient RegisterClient()
    {
        var client = Substitute.For<IDayPlanningClient>();
        Services.AddSingleton(client);
        return client;
    }

    private static TimeBlockDto MorningBlock(params PlannedActivityDto[] activities) => new() // params betekent dat je een variabel aantal argumenten kunt meegeven, C# bundelt die in een array
    {
        Id = 1,
        Name = "Morning",
        SortOrder = 1,
        StartTime = new TimeOnly(6, 0),
        EndTime = new TimeOnly(9, 0),
        Activities = activities
    };

    private static ClientResult<PlannedActivityDetailsDto> SuccessfulDetails(
        params PlannedActivityStepDto[] steps) =>
        new(HttpStatusCode.OK, new PlannedActivityDetailsDto
        {
            Id = 101,
            Name = "Clean the kitchen",
            Date = DateOnly.FromDateTime(DateTime.Today),
            TimeBlockId = 1,
            TimeBlockName = "Morning",
            StartTime = new TimeOnly(6, 0),
            EndTime = new TimeOnly(9, 0),
            Steps = steps
        });
}
