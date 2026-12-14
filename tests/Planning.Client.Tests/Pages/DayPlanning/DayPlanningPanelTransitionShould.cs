using System.Net;
using AngleSharp.Html.Dom;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;
using Shouldly;
using static Planning.Client.Pages.DayPlanningTestData;

namespace Planning.Client.Pages;

public class DayPlanningPanelTransitionShould : BunitContext
{
    public DayPlanningPanelTransitionShould()
    {
        JSInterop.SetupModule("./js/activityDialog.js")
            .SetupVoid("showModal", _ => true);
    }

    [Fact]
    public void KeepUnsavedEditWhenSwitchingActivitiesIsCancelled()
    {
        // Arrange
        var service = RegisterPlanningWithActivities();
        var cut = Render<DayPlanning>();
        OpenFirstActivityForEditing(cut);
        cut.Find("[data-testid='activity-name']").Input("Changed walk");

        // Act
        cut.FindAll("[data-testid='activity-open-button']")[1].Click();
        cut.Find("[data-testid='continue-editing-button']").Click();

        // Assert
        cut.FindAll("[role='alertdialog']").ShouldBeEmpty();
        ((IHtmlInputElement)cut.Find("[data-testid='activity-name']"))
            .Value.ShouldBe("Changed walk");
        cut.Find("[data-testid='activity-form-panel']").ShouldNotBeNull();
        cut.FindAll("[data-testid='planned-activity-row']")[0]
            .ClassList.Contains("is-selected").ShouldBeTrue();
        _ = service.DidNotReceive().GetActivityAsync(102, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SwitchActivitiesAfterDiscardingUnsavedEdit()
    {
        // Arrange
        RegisterPlanningWithActivities();
        var cut = Render<DayPlanning>();
        OpenFirstActivityForEditing(cut);
        cut.Find("[data-testid='activity-name']").Input("Changed walk");

        // Act
        cut.FindAll("[data-testid='activity-open-button']")[1].Click();
        cut.Find("[data-testid='discard-changes-button']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("[data-testid='activity-form-panel']").ShouldBeEmpty();
            cut.Find("[data-testid='activity-details-panel']").TextContent
                .ShouldContain("Read a book");
            var rows = cut.FindAll("[data-testid='planned-activity-row']");
            rows[0].ClassList.Contains("is-selected").ShouldBeFalse();
            rows[1].ClassList.Contains("is-selected").ShouldBeTrue();
        });
    }

    [Fact]
    public void KeepUnsavedCreationWhenChangingDayIsCancelled()
    {
        // Arrange
        RegisterPlanningWithActivities();
        var cut = Render<DayPlanning>();
        var originalDate = cut.Find("[data-testid='selected-date']").TextContent;
        cut.Find("[data-testid='global-add-activity-button']").Click();
        cut.Find("[data-testid='activity-name']").Input("New activity");

        // Act
        cut.Find("[data-testid='next-day-button']").Click();
        cut.Find("[data-testid='continue-editing-button']").Click();

        // Assert
        cut.Find("[data-testid='selected-date']").TextContent.ShouldBe(originalDate);
        ((IHtmlInputElement)cut.Find("[data-testid='activity-name']"))
            .Value.ShouldBe("New activity");
        cut.Find("[data-testid='activity-form-panel']").ShouldNotBeNull();
        cut.FindAll("[role='alertdialog']").ShouldBeEmpty();
    }

    [Fact]
    public void ChangeDayAfterDiscardingUnsavedCreation()
    {
        // Arrange
        RegisterPlanningWithActivities();
        var cut = Render<DayPlanning>();
        var tomorrow = DateOnly.FromDateTime(DateTime.Today).AddDays(1);
        cut.Find("[data-testid='global-add-activity-button']").Click();
        cut.Find("[data-testid='activity-name']").Input("New activity");

        // Act
        cut.Find("[data-testid='next-day-button']").Click();
        cut.Find("[data-testid='discard-changes-button']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("[data-testid='activity-form-panel']").ShouldBeEmpty();
            cut.Find(".day-planning-view").ClassList.Contains("has-side-panel")
                .ShouldBeFalse();
            Services.GetRequiredService<NavigationManager>().Uri
                .ShouldEndWith($"/dayplanning?date={tomorrow:yyyy-MM-dd}");
        });
    }

    [Fact]
    public void OpenAnotherFormAfterDiscardingUnsavedCreation()
    {
        // Arrange
        RegisterPlanningWithActivities();
        var cut = Render<DayPlanning>();
        cut.Find("[data-testid='global-add-activity-button']").Click();
        cut.Find("[data-testid='activity-name']").Input("Unsent activity");

        // Act
        cut.Find("[data-testid='time-block-1'] [data-testid='add-activity-button']")
            .Click();
        cut.Find("[data-testid='discard-changes-button']").Click();

        // Assert
        cut.FindAll("[role='alertdialog']").ShouldBeEmpty();
        cut.FindAll("[data-testid='activity-form-panel']").Count.ShouldBe(1);
        ((IHtmlInputElement)cut.Find("[data-testid='activity-name']"))
            .Value.ShouldBe(string.Empty);
        ((IHtmlSelectElement)cut.Find("[data-testid='activity-time-block']"))
            .Value.ShouldBe("1");
    }

    [Fact]
    public void OpenNewFormWithoutWarningWhenCurrentFormIsUnchanged()
    {
        // Arrange
        RegisterPlanningWithActivities();
        var cut = Render<DayPlanning>();
        cut.Find("[data-testid='global-add-activity-button']").Click();

        // Act
        cut.Find("[data-testid='time-block-1'] [data-testid='add-activity-button']")
            .Click();

        // Assert
        cut.FindAll("[role='alertdialog']").ShouldBeEmpty();
        cut.FindAll("[data-testid='activity-form-panel']").Count.ShouldBe(1);
        ((IHtmlInputElement)cut.Find("[data-testid='activity-name']"))
            .Value.ShouldBe(string.Empty);
        ((IHtmlSelectElement)cut.Find("[data-testid='activity-time-block']"))
            .Value.ShouldBe("1");
    }

    private static void OpenFirstActivityForEditing(IRenderedComponent<DayPlanning> cut)
    {
        cut.WaitForAssertion(() =>
            cut.FindAll("[data-testid='activity-open-button']").Count.ShouldBe(2));
        cut.FindAll("[data-testid='activity-open-button']")[0].Click();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-details-panel'] button[aria-label='Bewerken']")
                .ShouldNotBeNull());
        cut.Find("[data-testid='activity-details-panel'] button[aria-label='Bewerken']")
            .Click();
    }

    private IDayPlanningClient RegisterPlanningWithActivities()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var morning = Block(1, "Morning", 6, 9);
        morning.Activities =
        [
            new PlannedActivityDto { Id = 101, Name = "Morning walk" },
            new PlannedActivityDto { Id = 102, Name = "Read a book" }
        ];

        var service = Substitute.For<IDayPlanningClient>();
        service.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(new ClientResult<DayPlanningResponse>(
                HttpStatusCode.OK,
                new DayPlanningResponse
                {
                    Date = call.ArgAt<DateOnly>(0),
                    TimeBlocks = [morning]
                })));
        service.GetActivityAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var activityId = call.ArgAt<int>(0);
                return Task.FromResult(new ClientResult<PlannedActivityDetailsDto>(
                    HttpStatusCode.OK,
                    new PlannedActivityDetailsDto
                    {
                        Id = activityId,
                        Name = activityId == 101 ? "Morning walk" : "Read a book",
                        Date = today,
                        TimeBlockId = 1,
                        TimeBlockName = "Morning",
                        StartTime = morning.StartTime,
                        EndTime = morning.EndTime
                    }));
            });
        Services.AddSingleton(service);
        return service;
    }
}
