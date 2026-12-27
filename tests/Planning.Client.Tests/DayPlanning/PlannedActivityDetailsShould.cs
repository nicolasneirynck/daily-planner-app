using System.Net;
using Bunit;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.PlannedActivities;
using Shouldly;

namespace Planning.Client.Tests.DayPlanning;

public class PlannedActivityDetailsShould : BunitContext
{
    private readonly IDayPlanningClient _client = Substitute.For<IDayPlanningClient>();

    public PlannedActivityDetailsShould()
    {
        Services.AddSingleton(_client);
        JSInterop.SetupVoid("BitBlazorUI.Sortable.register", _ => true).SetVoidResult();
        JSInterop.SetupVoid("BitBlazorUI.Sortable.unregister", _ => true).SetVoidResult();
        var module = JSInterop.SetupModule("./js/actionSnackbar.js");
        module.SetupVoid("observe", _ => true).SetVoidResult();
        module.SetupVoid("disconnect", _ => true).SetVoidResult();
    }

    [Fact]
    public void ShowCompleteActivityDetailsWithoutInputFields()
    {
        // Arrange
        var activity = new PlannedActivityDetailsDto
        {
            Id = 101,
            Name = "Morning walk",
            Description = "Bring a jacket",
            Date = new DateOnly(2026, 11, 24),
            TimeBlockId = 1,
            TimeBlockName = "Ochtend",
            StartTime = new TimeOnly(6, 0),
            EndTime = new TimeOnly(9, 0),
            IsImportant = true
        };

        // Act
        var cut = Render<PlannedActivityDetails>(parameters => parameters
            .Add(component => component.Activity, activity));

        // Assert
        cut.Find("[data-testid='activity-detail-name']")
            .TextContent.Trim().ShouldBe("Morning walk");
        cut.Find("[data-testid='activity-detail-date']")
            .TextContent.Trim().ShouldBe("Dinsdag 24 november 2026");
        cut.Find("[data-testid='activity-detail-time-block']")
            .TextContent.Trim().ShouldBe("Ochtend");
        cut.Find("[data-testid='activity-detail-importance']")
            .TextContent.Trim().ShouldBe("Belangrijk");
        cut.Find("[data-testid='activity-detail-description']")
            .TextContent.Trim().ShouldBe("Bring a jacket");
        cut.FindAll("input, textarea, select").ShouldBeEmpty();
    }

    [Fact]
    public void HideOptionalSectionsWhenActivityHasNoDescriptionOrImportance()
    {
        // Arrange
        var activity = new PlannedActivityDetailsDto
        {
            Id = 101,
            Name = "Morning walk",
            Date = new DateOnly(2026, 11, 24),
            TimeBlockId = 1,
            TimeBlockName = "Ochtend",
            StartTime = new TimeOnly(6, 0),
            EndTime = new TimeOnly(9, 0)
        };

        // Act
        var cut = Render<PlannedActivityDetails>(parameters => parameters
            .Add(component => component.Activity, activity));

        // Assert
        cut.Find("[data-testid='activity-detail-name']")
            .TextContent.Trim().ShouldBe("Morning walk");
        cut.Find("[data-testid='activity-detail-date']")
            .TextContent.Trim().ShouldBe("Dinsdag 24 november 2026");
        cut.Find("[data-testid='activity-detail-time-block']")
            .TextContent.Trim().ShouldBe("Ochtend");
        cut.FindAll("[data-testid='activity-detail-importance']")
            .ShouldBeEmpty();
        cut.FindAll("[data-testid='activity-detail-description']")
            .ShouldBeEmpty();
    }

    [Fact]
    public void ShowUndoSnackbarAboveActivityActions()
    {
        // Act
        var cut = DeleteStepFromDetails();

        // Assert
        cut.FindAll("footer [data-testid='snackbar-action'], footer [data-testid='activity-detail-completion-toggle'], footer [data-testid='activity-detail-delete-button']")
            .Select(button => button.GetAttribute("data-testid"))
            .ShouldBe(["snackbar-action", "activity-detail-completion-toggle", "activity-detail-delete-button"]);
        cut.FindAll("[data-testid='snackbar-action']").Count.ShouldBe(1);
        cut.Find("footer [role='status']").TextContent.ShouldContain("Gather notes");
    }

    [Fact]
    public void RestoreStepFromActivityDetailsFooter()
    {
        // Arrange
        var cut = DeleteStepFromDetails();
        _client.RestoreStepAsync(101, Arg.Any<RestoreStepRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ClientResult<PlannedActivityStepDto>(HttpStatusCode.Created,
                new PlannedActivityStepDto { Id = 18, Name = "Gather notes", SortOrder = 1 }));

        // Act
        cut.Find("footer [data-testid='snackbar-action']").Click();

        // Assert
        cut.Find("[data-testid='step-name-text']").TextContent.Trim().ShouldBe("Gather notes");
        cut.FindAll("[data-testid='snackbar-action']").ShouldBeEmpty();
    }

    [Fact]
    public void RemoveUndoSnackbarWhenSwitchingActivities()
    {
        // Arrange
        var cut = DeleteStepFromDetails();
        cut.Find("footer [data-testid='snackbar-action']");

        // Act
        cut.Render(parameters => parameters.Add(c => c.Activity, new PlannedActivityDetailsDto
        {
            Id = 102, Name = "Read a book", Date = new DateOnly(2026, 12, 20),
            TimeBlockId = 1, TimeBlockName = "Morning", StartTime = new(6, 0), EndTime = new(9, 0)
        }));

        // Assert
        cut.Find("[data-testid='activity-detail-name']").TextContent.ShouldBe("Read a book");
        cut.FindAll("[data-testid='snackbar-action']").ShouldBeEmpty();
    }

    private IRenderedComponent<PlannedActivityDetails> DeleteStepFromDetails()
    {
        var activity = new PlannedActivityDetailsDto
        {
            Id = 101, Name = "Prepare presentation", Date = new DateOnly(2026, 12, 20),
            TimeBlockId = 1, TimeBlockName = "Morning", StartTime = new(6, 0), EndTime = new(9, 0),
            Steps = [new PlannedActivityStepDto { Id = 11, Name = "Gather notes", SortOrder = 1 }]
        };
        _client.DeleteStepAsync(101, 11, Arg.Any<CancellationToken>())
            .Returns(new ClientResult(HttpStatusCode.NoContent));
        var cut = Render<PlannedActivityDetails>(parameters => parameters.Add(c => c.Activity, activity));
        cut.Find("[data-testid='delete-step-button']").Click();
        return cut;
    }
}
