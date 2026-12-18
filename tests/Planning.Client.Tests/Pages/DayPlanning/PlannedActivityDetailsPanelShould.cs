using System.Net;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;
using Shouldly;
using static Planning.Client.Pages.DayPlanningTestData;

namespace Planning.Client.Pages;

public class PlannedActivityDetailsPanelShould : BunitContext
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ToggleActivityCompletionFromDesktopDetailsAndUpdateDayPlanning(
        bool initialStatus,
        bool updatedStatus)
    {
        // Arrange
        var service = RegisterServiceWithActivity(initialStatus);
        service.SetActivityCompletionAsync(101, updatedStatus, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult(HttpStatusCode.NoContent)));
        var cut = Render<DayPlanning>();

        // Act
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-open-button']").ShouldNotBeNull());
        cut.Find("[data-testid='activity-open-button']").Click();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-details-panel'] [data-testid='activity-detail-completion-toggle']")
                .ShouldNotBeNull());
        cut.Find("[data-testid='activity-details-panel'] [data-testid='activity-detail-completion-toggle']")
            .Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            _ = service.Received(1).SetActivityCompletionAsync(
                101, updatedStatus, Arg.Any<CancellationToken>());
            var expectedPressed = updatedStatus ? "true" : "false";
            cut.Find("[data-testid='activity-detail-completion-toggle']")
                .GetAttribute("aria-pressed").ShouldBe(expectedPressed);
            cut.Find("[data-testid='activity-completion-toggle']")
                .GetAttribute("aria-pressed").ShouldBe(expectedPressed);
        });
    }

    [Fact]
    public void KeepCompletionStatusAndShowErrorWhenDesktopDetailsUpdateFails()
    {
        // Arrange
        var service = RegisterServiceWithActivity(isCompleted: false);
        service.SetActivityCompletionAsync(101, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult(
                HttpStatusCode.UnprocessableEntity, "Save failed.")));
        var cut = Render<DayPlanning>();

        // Act
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-open-button']").ShouldNotBeNull());
        cut.Find("[data-testid='activity-open-button']").Click();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-detail-completion-toggle']").ShouldNotBeNull());
        cut.Find("[data-testid='activity-detail-completion-toggle']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            _ = service.Received(1).SetActivityCompletionAsync(
                101, true, Arg.Any<CancellationToken>());
            cut.Find("[data-testid='activity-detail-completion-toggle']")
                .GetAttribute("aria-pressed").ShouldBe("false");
            cut.Find("[data-testid='activity-completion-toggle']")
                .GetAttribute("aria-pressed").ShouldBe("false");
            cut.Find("[data-testid='activity-details-panel'] [role='alert']")
                .TextContent.ShouldContain("Status wijzigen is niet gelukt.");
        });
    }

    [Fact]
    public void ShowDetailsLoadErrorWithoutHidingDayPlanning()
    {
        // Arrange
        var service = RegisterServiceWithActivity(isCompleted: false);
        service.GetActivityAsync(101, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<PlannedActivityDetailsDto>(
                HttpStatusCode.InternalServerError, null)));
        var cut = Render<DayPlanning>();

        // Act
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-open-button']").ShouldNotBeNull());
        cut.Find("[data-testid='activity-open-button']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='activity-details-panel'] [role='alert']")
                .TextContent.ShouldContain("De activiteit kon niet geladen worden.");
            cut.Find(".day-planning-main [data-testid='selected-date']")
                .ShouldNotBeNull();
            cut.Find("[data-testid='planned-activity-row']")
                .ClassList.Contains("is-selected").ShouldBeTrue();
        });
    }

    [Fact]
    public void ShowNewStepInDayPlanningAfterClosingDesktopDetails()
    {
        // Arrange
        JSInterop.SetupVoid("BitBlazorUI.Sortable.register", _ => true);
        JSInterop.SetupVoid("BitBlazorUI.Sortable.unregister", _ => true);
        var client = RegisterServiceWithActivity(isCompleted: false);
        client.AddStepAsync(101, Arg.Any<AddPlannedActivityStepRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<PlannedActivityStepDto>(
                HttpStatusCode.Created,
                new PlannedActivityStepDto
                {
                    Id = 201,
                    Name = "Put on walking shoes",
                    SortOrder = 0
                })));
        var cut = Render<DayPlanning>();

        // Act
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-open-button']").ShouldNotBeNull());
        cut.Find("[data-testid='activity-open-button']").Click();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-details-panel'] [data-testid='add-step-button']")
                .ShouldNotBeNull());
        cut.Find("[data-testid='add-step-button']").Click();
        cut.Find("[data-testid='step-name']").Input("Put on walking shoes");
        cut.Find("form.step-plan-form").Submit();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='step-item']").TextContent
                .ShouldContain("Put on walking shoes"));
        cut.Find("[data-testid='activity-details-panel'] button[aria-label='Sluiten']")
            .Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("[data-testid='activity-details-panel']").ShouldBeEmpty();
            cut.Find("[data-testid='day-planning-step-plan-toggle']")
                .TextContent.ShouldContain("1 stap");
            _ = client.Received(1).AddStepAsync(
                101,
                Arg.Is<AddPlannedActivityStepRequest>(request => request.Name == "Put on walking shoes"),
                Arg.Any<CancellationToken>());
        });
    }

    private IDayPlanningClient RegisterServiceWithActivity(bool isCompleted)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var morning = Block(1, "Morning", 6, 9);
        morning.Activities =
        [
            new PlannedActivityDto
            {
                Id = 101,
                Name = "Morning walk",
                IsCompleted = isCompleted
            }
        ];
        var details = new PlannedActivityDetailsDto
        {
            Id = 101,
            Name = "Morning walk",
            Date = today,
            TimeBlockId = 1,
            TimeBlockName = "Morning",
            StartTime = new TimeOnly(6, 0),
            EndTime = new TimeOnly(9, 0),
            IsCompleted = isCompleted
        };

        var service = Substitute.For<IDayPlanningClient>();
        service.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(
                HttpStatusCode.OK,
                new DayPlanningResponse { Date = today, TimeBlocks = [morning] })));
        service.GetActivityAsync(101, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<PlannedActivityDetailsDto>(
                HttpStatusCode.OK, details)));
        Services.AddSingleton(service);
        return service;
    }
}
