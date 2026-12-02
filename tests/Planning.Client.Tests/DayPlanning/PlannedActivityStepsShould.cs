using System.Net;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.PlannedActivities;
using Shouldly;

namespace Planning.Client.Tests.DayPlanning;

public class PlannedActivityStepsShould : BunitContext
{
    [Fact]
    public void ShowEmptyStateWhenActivityHasNoSteps()
    {
        // Arrange
        RegisterClient();
        var activity = ActivityWithoutSteps();

        // Act
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));

        // Assert
        cut.Find("[data-testid='step-count']").TextContent.ShouldContain("Nog geen stappen");
        cut.Find("[data-testid='empty-steps'] img")
            .GetAttribute("src").ShouldEndWith("empty-steps-illustration.svg");
        cut.Find("[data-testid='empty-steps']").TextContent
            .ShouldContain("Maak beginnen makkelijker");
        cut.FindAll("[data-testid='step-item']").ShouldBeEmpty();
        cut.Find("[data-testid='add-step-button']").ShouldNotBeNull();
    }

    [Fact]
    public void ShowStoredStepsInSortOrder()
    {
        // Arrange
        RegisterClient();
        var activity = ActivityWithoutSteps();
        activity.Steps =
        [
            new PlannedActivityStepDto { Id = 13, Name = "Sweep the floor", SortOrder = 2 },
            new PlannedActivityStepDto { Id = 11, Name = "Clear the counter", SortOrder = 0 },
            new PlannedActivityStepDto { Id = 12, Name = "Take out the trash", SortOrder = 1 }
        ];

        // Act
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));

        // Assert
        cut.Find("[data-testid='step-count']").TextContent.ShouldContain("3 stappen");
        cut.FindAll("[data-testid='step-number']")
            .Select(number => number.TextContent.Trim())
            .ShouldBe(["1", "2", "3"]);
        cut.FindAll("[data-testid='step-name-text']")
            .Select(name => name.TextContent.Trim())
            .ShouldBe(["Clear the counter", "Take out the trash", "Sweep the floor"]);
        cut.FindAll("[data-testid='empty-steps']").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectStepNamesWithoutVisibleCharacters(string name)
    {
        // Arrange
        var client = RegisterClient();
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, ActivityWithoutSteps()));

        // Act
        cut.Find("[data-testid='add-step-button']").Click();
        cut.Find("[data-testid='step-name']").Input(name);
        cut.Find("form.step-plan-form").Submit();

        // Assert
        cut.Find("[data-testid='step-name-error']").TextContent
            .ShouldContain("Vul een naam in.");
        cut.Find("[data-testid='step-name']")
            .GetAttribute("aria-invalid").ShouldBe("true");
        _ = client.DidNotReceive().AddStepAsync(
            Arg.Any<int>(), Arg.Any<AddPlannedActivityStepRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void RejectStepNameLongerThan250Characters()
    {
        // Arrange
        var client = RegisterClient();
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, ActivityWithoutSteps()));

        // Act
        cut.Find("[data-testid='add-step-button']").Click();
        cut.Find("[data-testid='step-name']").Input(new string('a', 251));
        cut.Find("form.step-plan-form").Submit();

        // Assert
        cut.Find("[data-testid='step-name-error']").TextContent
            .ShouldContain("maximaal 250 tekens");
        _ = client.DidNotReceive().AddStepAsync(
            Arg.Any<int>(), Arg.Any<AddPlannedActivityStepRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ShowSavedStepImmediately()
    {
        // Arrange
        var client = RegisterClient();
        var name = new string('a', 250);
        client.AddStepAsync(101, Arg.Any<AddPlannedActivityStepRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<PlannedActivityStepDto>(
                HttpStatusCode.Created,
                new PlannedActivityStepDto { Id = 21, Name = name, SortOrder = 0 })));
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, ActivityWithoutSteps()));

        // Act
        cut.Find("[data-testid='add-step-button']").Click();
        cut.Find("[data-testid='step-name']").Input(name);
        cut.Find("form.step-plan-form").Submit();

        // Assert
        cut.WaitForAssertion(() =>
        {
            _ = client.Received(1).AddStepAsync(
                101,
                Arg.Is<AddPlannedActivityStepRequest>(request => request.Name == name),
                Arg.Any<CancellationToken>());
            cut.Find("[data-testid='step-count']").TextContent.ShouldContain("1 stap");
            cut.Find("[data-testid='step-item']").TextContent.ShouldContain(name);
            cut.FindAll("[data-testid='empty-steps']").ShouldBeEmpty();
        });
    }

    [Fact]
    public void KeepEnteredNameWhenSavingFails()
    {
        // Arrange
        var client = RegisterClient();
        client.AddStepAsync(101, Arg.Any<AddPlannedActivityStepRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<PlannedActivityStepDto>(
                HttpStatusCode.InternalServerError, null, "Save failed.")));
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, ActivityWithoutSteps()));

        // Act
        cut.Find("[data-testid='add-step-button']").Click();
        cut.Find("[data-testid='step-name']").Input("Clean the counter");
        cut.Find("form.step-plan-form").Submit();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='step-save-error']").TextContent
                .ShouldContain("Opslaan is niet gelukt");
            cut.Find("[data-testid='step-name']")
                .GetAttribute("value").ShouldBe("Clean the counter");
            cut.FindAll("[data-testid='step-item']").ShouldBeEmpty();
        });
    }

    private IDayPlanningClient RegisterClient()
    {
        var client = Substitute.For<IDayPlanningClient>();
        Services.AddSingleton(client);
        return client;
    }

    private static PlannedActivityDetailsDto ActivityWithoutSteps() => new()
    {
        Id = 101,
        Name = "Clean the kitchen",
        Date = new DateOnly(2026, 12, 2),
        TimeBlockId = 1,
        TimeBlockName = "Morning",
        StartTime = new TimeOnly(6, 0),
        EndTime = new TimeOnly(9, 0)
    };
}
