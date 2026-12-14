using System.Net;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;
using Shouldly;
using static Planning.Client.Pages.DayPlanningTestData;

namespace Planning.Client.Pages;

public class PlannedActivityDetailsNavigationShould : BunitContext
{
    [Fact]
    public void LinkToActivityDetailsOnMobile()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var morning = Block(1, "Morning", 6, 9);
        morning.Activities = [new PlannedActivityDto { Id = 101, Name = "Morning walk" }];
        var service = Substitute.For<IDayPlanningClient>();
        service.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(
                HttpStatusCode.OK,
                new DayPlanningResponse { Date = today, TimeBlocks = [morning] })));
        Services.AddSingleton(service);

        // Act
        var cut = Render<DayPlanning>();

        // Assert
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='mobile-activity-open-link']")
                .GetAttribute("href")
                .ShouldBe($"/dayplanning/activities/101?date={today:yyyy-MM-dd}"));
    }

    [Fact]
    public void OpenSelectedActivityDetailsBesideDayPlanning()
    {
        // Arrange
        var service = RegisterServiceWithActivities();
        var cut = Render<DayPlanning>();

        // Act
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-open-button']").ShouldNotBeNull());
        cut.Find("[data-testid='activity-open-button']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='activity-details-panel']").TextContent
                .ShouldContain("Morning walk");
            cut.Find(".day-planning-main [data-testid='selected-date']")
                .ShouldNotBeNull();
            cut.Find(".day-planning-view").ClassList.Contains("has-side-panel")
                .ShouldBeTrue();
            cut.Find("[data-testid='planned-activity-row']")
                .ClassList.Contains("is-selected").ShouldBeTrue();
            _ = service.Received(1).GetActivityAsync(
                101, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public void SwitchDirectlyBetweenActivitiesInTheSidePanel()
    {
        // Arrange
        var service = RegisterServiceWithActivities();
        var cut = Render<DayPlanning>();
        cut.WaitForAssertion(() =>
            cut.FindAll("[data-testid='activity-open-button']").Count.ShouldBe(2));

        // Act
        cut.FindAll("[data-testid='activity-open-button']")[0].Click();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-details-panel']").TextContent
                .ShouldContain("Morning walk"));
        cut.FindAll("[data-testid='activity-open-button']")[1].Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("[data-testid='activity-details-panel']").Count.ShouldBe(1);
            cut.Find("[data-testid='activity-details-panel']").TextContent
                .ShouldContain("Read a book");
            var rows = cut.FindAll("[data-testid='planned-activity-row']");
            rows[0].ClassList.Contains("is-selected").ShouldBeFalse();
            rows[1].ClassList.Contains("is-selected").ShouldBeTrue();
            _ = service.Received(1).GetActivityAsync(102, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public void CloseActivityDetailsAndRestorePlanningWidth()
    {
        // Arrange
        RegisterServiceWithActivities();
        var cut = Render<DayPlanning>();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-open-button']").ShouldNotBeNull());
        cut.Find("[data-testid='activity-open-button']").Click();
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='activity-details-panel']").ShouldNotBeNull());

        // Act
        cut.Find("[data-testid='activity-details-panel'] button[aria-label='Sluiten']")
            .Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("[data-testid='activity-details-panel']").ShouldBeEmpty();
            cut.Find(".day-planning-view").ClassList.Contains("has-side-panel")
                .ShouldBeFalse();
            cut.Find("[data-testid='planned-activity-row']")
                .ClassList.Contains("is-selected").ShouldBeFalse();
            cut.Find(".day-planning-main [data-testid='selected-date']")
                .ShouldNotBeNull();
        });
    }

    private IDayPlanningClient RegisterServiceWithActivities()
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
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(
                HttpStatusCode.OK,
                new DayPlanningResponse { Date = today, TimeBlocks = [morning] })));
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
