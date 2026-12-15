using System.Net;
using Microsoft.AspNetCore.Components;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;
using Shouldly;
using static Planning.Client.Pages.DayPlanningTestData;

namespace Planning.Client.Pages;

public class DayPlanningDisplayShould : BunitContext
{
    [Fact]
    public void ShowLoadErrorWithoutTimeBlocksOrAddActions()
    {
        var service = Substitute.For<IDayPlanningClient>();
        service.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(
                HttpStatusCode.InternalServerError, null)));
        Services.AddSingleton(service);

        var cut = Render<DayPlanning>();

        cut.WaitForAssertion(() =>
        {
            cut.Find(".day-planning-main [role='alert']").TextContent.Trim()
                .ShouldBe("De dagplanning kon niet geladen worden.");
            cut.FindAll("[data-testid='time-block-name']").ShouldBeEmpty();
            cut.FindAll("[data-testid='add-activity-button']").ShouldBeEmpty();
            cut.FindAll("[data-testid='mobile-add-activity-link']").ShouldBeEmpty();
            cut.FindAll("[data-testid='global-add-activity-button']").ShouldBeEmpty();
            cut.FindAll("[data-testid='mobile-global-add-activity-link']").ShouldBeEmpty();
        });
    }

    [Fact]
    public void ShowAllEmptyTimeBlocksInSortOrder()
    {
        // Arrange
        var blocks = new[]
        {
            Block(3, "Middag", 12, 14),
            Block(1, "Ochtend", 6, 9),
            Block(6, "Avond", 18, 23),
            Block(2, "Voormiddag", 9, 12),
            Block(5, "Late namiddag", 16, 18),
            Block(4, "Vroege namiddag", 14, 16)
        };

        var service = Substitute.For<IDayPlanningClient>();
        service.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(HttpStatusCode.OK, new DayPlanningResponse
            {
                Date = DateOnly.FromDateTime(DateTime.Today),
                TimeBlocks = blocks
            })));
        Services.AddSingleton(service);

        // Act
        var cut = Render<DayPlanning>();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("[data-testid='time-block-name']")
                .Select(heading => heading.TextContent.Trim())
                .ToArray()
                .ShouldBe([
                    "Ochtend",
                    "Voormiddag",
                    "Middag",
                    "Vroege namiddag",
                    "Late namiddag",
                    "Avond"
                ]);
        });
    }

    [Fact]
    public void ShowActivitiesInsideTheirTimeBlocks()
    {
        // Arrange
        var morning = Block(1, "Ochtend", 6, 9);
        morning.Activities =
        [
            new PlannedActivityDto { Id = 101, Name = "Morning walk" },
            new PlannedActivityDto { Id = 102, Name = "Read a book" }
        ];

        var midday = Block(3, "Middag", 12, 14);

        var evening = Block(6, "Avond", 18, 23);
        evening.Activities =
        [
            new PlannedActivityDto { Id = 103, Name = "Evening routine" }
        ];

        var service = Substitute.For<IDayPlanningClient>();
        service.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(HttpStatusCode.OK, new DayPlanningResponse
            {
                Date = DateOnly.FromDateTime(DateTime.Today),
                TimeBlocks = [morning, midday, evening]
            })));
        Services.AddSingleton(service);

        // Act
        var cut = Render<DayPlanning>();

        // Assert
        cut.WaitForAssertion(() =>
        {
            // De test zoekt dus alle elementen met data-testid="planned-activity-name" binnen het tijdsblok met data-testid="time-block-1". Dat mogen directe kinderen zijn, maar ook dieper geneste elementen.
            cut.FindAll("[data-testid='time-block-1'] [data-testid='planned-activity-name']")
                .Select(activity => activity.TextContent.Trim())
                .ToArray()
                .ShouldBe(["Morning walk", "Read a book"]);

            cut.FindAll("[data-testid='time-block-3'] [data-testid='planned-activity-name']")
                .ShouldBeEmpty();

            cut.FindAll("[data-testid='time-block-6'] [data-testid='planned-activity-name']")
                .Select(activity => activity.TextContent.Trim())
                .ToArray()
                .ShouldBe(["Evening routine"]);
        });
    }

    [Fact]
    public void OpenStepsWithoutOpeningActivityDetails()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var morning = Block(1, "Morning", 6, 9);
        morning.Activities =
        [
            new PlannedActivityDto { Id = 101, Name = "Clean the kitchen", StepCount = 1 }
        ];

        var client = Substitute.For<IDayPlanningClient>();

        client.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(
                HttpStatusCode.OK,
                new DayPlanningResponse { Date = today, TimeBlocks = [morning] })));

        client.GetActivityAsync(101, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<PlannedActivityDetailsDto>(
                HttpStatusCode.OK,
                new PlannedActivityDetailsDto
                {
                    Id = 101,
                    Name = "Clean the kitchen",
                    Date = today,
                    TimeBlockId = morning.Id,
                    TimeBlockName = morning.Name,
                    StartTime = morning.StartTime,
                    EndTime = morning.EndTime,
                    Steps =
                    [
                        new PlannedActivityStepDto
                        {
                            Id = 11,
                            Name = "Clear the counter",
                            SortOrder = 0
                        }
                    ]
                })));
        Services.AddSingleton(client);

        var cut = Render<DayPlanning>();
        var originalUri = Services.GetRequiredService<NavigationManager>().Uri;

        // Act
        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='day-planning-step-plan-toggle']").ShouldNotBeNull());
        cut.Find("[data-testid='day-planning-step-plan-toggle']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='day-planning-step-plan-step-name']").TextContent
                .ShouldContain("Clear the counter");
            cut.FindAll("[data-testid='activity-details-panel']")
                .ShouldBeEmpty();
            cut.FindAll("[data-testid='activity-form-panel']")
                .ShouldBeEmpty();
            Services.GetRequiredService<NavigationManager>().Uri
                .ShouldBe(originalUri);
            _ = client.Received(1).GetActivityAsync(
                101, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public void ShowFlagOnlyForImportantActivities()
    {
        // Arrange
        var morning = Block(1, "Morning", 6, 9);
        morning.Activities =
        [
            new PlannedActivityDto
            {
                Id = 101,
                Name = "Morning walk",
                IsImportant = true
            },
            new PlannedActivityDto
            {
                Id = 102,
                Name = "Read a book",
                IsImportant = false
            }
        ];

        var service = Substitute.For<IDayPlanningClient>();
        service.GetDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult<DayPlanningResponse>(
                HttpStatusCode.OK,
                new DayPlanningResponse
                {
                    Date = DateOnly.FromDateTime(DateTime.Today),
                    TimeBlocks = [morning]
                })));
        Services.AddSingleton(service);

        // Act
        var cut = Render<DayPlanning>();

        // Assert
        cut.WaitForAssertion(() =>
        {
            var rows = cut.FindAll("[data-testid='planned-activity-row']");
            rows.Count.ShouldBe(2);
            rows[0].QuerySelectorAll("[data-testid='activity-important-flag']")
                .Length.ShouldBe(1);
            rows[1].QuerySelectorAll("[data-testid='activity-important-flag']")
                .ShouldBeEmpty();
        });
    }
}
