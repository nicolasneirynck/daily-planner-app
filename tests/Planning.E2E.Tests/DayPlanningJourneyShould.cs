using System.Globalization;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using Xunit;

namespace Planning.E2E.Tests;

/// <summary>
/// Exercises day-planning journeys through a real browser, HTTP server, and test database.
/// </summary>
/// <param name="environment">The shared server, database, and test user for these journeys.</param>
public class DayPlanningJourneyShould(E2ETestEnvironment environment)
    : PageTest, IClassFixture<E2ETestEnvironment>
{
    private string BaseUrl =>
        environment.BaseAddress.ToString().TrimEnd('/');

    [Fact]
    public async Task ShowPlanningAndNavigateBetweenDays()
    {
        // Arrange
        await DayPlanningTestData.EnsureTimeBlocksAsync(environment);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var tomorrow = today.AddDays(1);

        // Act: open today
        await LogInToDayPlanningAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/dayplanning");
        await Expect(Page.GetByTestId("selected-date"))
            .ToHaveTextAsync(ExpectedDateLabel(today));
        await Expect(Page.GetByTestId("time-block-name")).ToHaveCountAsync(6);

        // Act: go to tomorrow
        await Page.RunAndWaitForResponseAsync(
            () => Page.GetByTestId("next-day-button").ClickAsync(),
            response => response.Url.EndsWith($"/api/day-planning/{tomorrow:yyyy-MM-dd}")
                        && response.Status == 200);

        // Assert
        await Expect(Page.GetByTestId("selected-date"))
            .ToHaveTextAsync(ExpectedDateLabel(tomorrow));
        await Expect(Page.GetByTestId("time-block-name")).ToHaveCountAsync(6);

        // Act: return to today
        await Page.RunAndWaitForResponseAsync(
            () => Page.GetByTestId("today-button").ClickAsync(),
            response => response.Url.EndsWith($"/api/day-planning/{today:yyyy-MM-dd}")
                        && response.Status == 200);

        // Assert
        await Expect(Page.GetByTestId("selected-date"))
            .ToHaveTextAsync(ExpectedDateLabel(today));
        await Expect(Page.GetByTestId("time-block-name")).ToHaveCountAsync(6);
    }

    [Fact]
    public async Task ShowCreatedActivityDescriptionInDesktopDetailsAfterReload()
    {
        // Arrange
        await DayPlanningTestData.EnsureTimeBlocksAsync(environment);
        var activityName = $"Read a book {Guid.NewGuid():N}";
        var activityDescription = "Bring the library card";

        await Page.SetViewportSizeAsync(1440, 900);
        await LogInToDayPlanningAsync();

        /* AriaRole.Region betekent: zoek een benoemd gedeelte van de pagina.
           Name = "Ochtend" -> kiest het gedeelte met de toegankelijke naam “Ochtend”. 
           In de huidige dagplanning is dat gedeelte een <section> waarvan de naam aan de kop “Ochtend” is gekoppeld. 
           Zo voorkom je dat de test per ongeluk een knop in een ander tijdsblok gebruikt.*/
        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });

        // Act: add an activity to the selected time block
        await morning.GetByTestId("add-activity-button").ClickAsync();
        await Page.GetByTestId("activity-name").FillAsync(activityName);
        await Page.GetByTestId("activity-description").FillAsync(activityDescription);
        await Page.GetByTestId("submit-activity-button").ClickAsync();

        // Assert: it appears immediately in the selected block
        await Expect(morning.GetByText(activityName, new() { Exact = true })) // Exact = true vraagt om precies de tekst in activityName, zonder extra woorden.
            .ToBeVisibleAsync();

        // Act: reopen the day
        await Page.ReloadAsync();

        // Assert: it is still there
        await Expect(morning.GetByText(activityName, new() { Exact = true }))
            .ToBeVisibleAsync();

        // Act: open the saved activity
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        await activity.GetByTestId("activity-open-button").ClickAsync();

        // Assert: the saved description is available
        var detailsPanel = Page.GetByTestId("activity-details-panel");
        await Expect(detailsPanel.GetByTestId("activity-detail-description"))
            .ToHaveTextAsync(activityDescription);
        await Expect(Page.GetByTestId("selected-date")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task ShowActivityAsPageBelowSplitViewBreakpoint()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, activityName, today);
        await Page.SetViewportSizeAsync(1199, 900);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        var pageLink = activity.GetByTestId("mobile-activity-open-link");
        var pageUrl = await pageLink.GetAttributeAsync("href");

        // Act
        await Expect(pageLink).ToBeVisibleAsync();
        await pageLink.ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}{pageUrl}");
        await Expect(Page.Locator(".activity-details-page")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("activity-detail-name"))
            .ToHaveTextAsync(activityName);
        await Expect(Page.GetByTestId("activity-details-panel")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task AddAndEditActivityOnMobilePageWithoutLosingUnsavedChanges()
    {
        // Arrange
        await DayPlanningTestData.EnsureTimeBlocksAsync(environment);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        var editedName = $"Long morning walk {Guid.NewGuid():N}";

        await Page.SetViewportSizeAsync(390, 844);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });

        // Act: add through the mobile page
        await morning.GetByTestId("mobile-add-activity-link").ClickAsync();
        await Expect(Page.GetByTestId("activity-form-page")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("activity-form-page")
                .GetByRole(AriaRole.Heading, new() { Name = "Activiteit toevoegen" }))
            .ToBeFocusedAsync();
        await Expect(Page.GetByTestId("activity-time-block").Locator("option:checked"))
            .ToHaveTextAsync("Ochtend");
        await Page.GetByTestId("activity-name").FillAsync(activityName);
        await Page.GetByTestId("submit-activity-button").ClickAsync();

        // Assert: return to the selected day
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/dayplanning?date={today:yyyy-MM-dd}");
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        await Expect(activity).ToBeVisibleAsync();

        // Act: edit through the mobile page and use browser Back
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();
        await Expect(Page.GetByTestId("activity-detail-name"))
            .ToHaveTextAsync(activityName);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Bewerken" }).ClickAsync();
        await Expect(Page.GetByTestId("activity-form-page")).ToBeVisibleAsync();
        await Page.GetByTestId("activity-name").FillAsync(editedName);
        await Page.EvaluateAsync("history.back()");

        // Assert: keep the unsaved edit and finish saving it
        await Expect(Page.GetByRole(AriaRole.Alertdialog)).ToBeVisibleAsync();
        await Page.GetByTestId("continue-editing-button").ClickAsync();
        await Expect(Page.GetByTestId("activity-name")).ToHaveValueAsync(editedName);
        await Page.GetByTestId("update-activity-button").ClickAsync();

        await Expect(Page.GetByTestId("activity-detail-name"))
            .ToHaveTextAsync(editedName);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/dayplanning?date={today:yyyy-MM-dd}");
        var editedActivity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = editedName });
        await Expect(editedActivity).ToBeVisibleAsync();

        // Assert: the edit persists after reload
        await Page.ReloadAsync();
        await Expect(editedActivity).ToBeVisibleAsync();
    }

    [Fact]
    public async Task KeepAddedStepsInOrderAfterReopeningMobileActivity()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        const string firstStep = "Put on walking shoes";
        const string secondStep = "Fill water bottle";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, activityName, today);
        
        await Page.SetViewportSizeAsync(390, 844);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();
        
        var stepPlan = Page.GetByRole(AriaRole.Region, new() { Name = "Stappenplan" });
        await Expect(stepPlan.GetByTestId("step-count"))
            .ToHaveTextAsync("Nog geen stappen");

        // Act: save each step separately
        foreach (var stepName in new[] { firstStep, secondStep })
        {
            await stepPlan.GetByTestId("add-step-button").ClickAsync();
            await stepPlan.GetByTestId("step-name").FillAsync(stepName);
            await Page.RunAndWaitForResponseAsync(
                () => stepPlan.GetByTestId("save-step-button").ClickAsync(),
                response => response.Request.Method == "POST"
                            && response.Url.Contains("/api/day-planning/activities/")
                            && response.Url.EndsWith("/steps")
                            && response.Status == 201);
        }

        // Assert: both steps appear immediately in insertion order
        await Expect(stepPlan.GetByTestId("step-name-text"))
            .ToHaveTextAsync(new[] { firstStep, secondStep });

        // Act: leave, reload, and reopen the activity
        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();
        await Page.ReloadAsync();
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();

        // Assert: saved steps remain in the same order
        await Expect(stepPlan.GetByTestId("step-name-text"))
            .ToHaveTextAsync(new[] { firstStep, secondStep });

        // Act: return to the day planning and open the steps there
        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();
        var stepPlanToggle = activity.GetByTestId("day-planning-step-plan-toggle");

        // Assert: the step plan starts collapsed and shows the saved count
        await Expect(stepPlanToggle).ToHaveTextAsync("2 stappen");
        await Expect(stepPlanToggle).ToHaveAttributeAsync("aria-expanded", "false");

        // Act
        await stepPlanToggle.ClickAsync();

        // Assert: the steps are available without leaving the day planning
        await Expect(stepPlanToggle).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(activity.GetByTestId("day-planning-step-plan-step-name"))
            .ToHaveTextAsync(new[] { firstStep, secondStep });
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/dayplanning?date={today:yyyy-MM-dd}");
    }

    [Fact]
    public async Task KeepDraggedStepOrderAfterReopeningActivity()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        const string firstStep = "Put on walking shoes";
        const string secondStep = "Fill water bottle";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, activityName, today, firstStep, secondStep);

        await Page.SetViewportSizeAsync(1440, 900);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        await activity.GetByTestId("activity-open-button").ClickAsync();

        var stepPlan = Page.GetByRole(AriaRole.Region, new() { Name = "Stappenplan" });
        await Expect(stepPlan.GetByTestId("step-name-text"))
            .ToHaveTextAsync(new[] { firstStep, secondStep });
        var firstRow = await stepPlan.GetByTestId("step-row-label").Nth(0).BoundingBoxAsync(); // BoundingBoxAsync() vraagt Playwright waar een element op het scherm staat en hoe groot het is. firstRow bevat daarna ongeveer X, Y, Width en Height in pixels. Een sleep-test kan daarmee bijvoorbeeld het midden van de rij berekenen en de muis daarheen bewegen
        var secondRow = await stepPlan.GetByTestId("step-row-label").Nth(1).BoundingBoxAsync();
        Assert.NotNull(firstRow);
        Assert.NotNull(secondRow);

        // Act: hold the second row before dragging it above the first
        /*
         * RunAndWaitForResponseAsync doet twee dingen in de juiste volgorde:
           1. Playwright begint te luisteren naar netwerkresponses van de pagina.
           2. Het voert de meegegeven actie uit: hier de muisbeweging waarmee je de stap versleept.
           
           De tweede parameter is een filter. Playwright wacht op een response waarvan het verzoek PUT is, de URL bij de activiteit hoort en eindigt op /position, en de status 204 is.
         */
        await Page.RunAndWaitForResponseAsync(async () =>
            {
                await Page.Mouse.MoveAsync(secondRow.X + secondRow.Width / 2,
                    secondRow.Y + secondRow.Height / 2);
                await Page.Mouse.DownAsync();
                await Task.Delay(300);
                await Page.Mouse.MoveAsync(firstRow.X + firstRow.Width / 2,
                    firstRow.Y + firstRow.Height / 2, new() { Steps = 12 });
                await Page.Mouse.UpAsync();
            },
            response => response.Request.Method == "PUT"
                        && response.Url.Contains("/api/day-planning/activities/")
                        && response.Url.EndsWith("/position")
                        && response.Status == 204);

        // Assert: the order changes immediately without completing either step
        await Expect(stepPlan.GetByTestId("step-name-text"))
            .ToHaveTextAsync(new[] { secondStep, firstStep });
        await Expect(stepPlan.GetByTestId("step-completion-checkbox").Nth(0))
            .Not.ToBeCheckedAsync();
        await Expect(stepPlan.GetByTestId("step-completion-checkbox").Nth(1))
            .Not.ToBeCheckedAsync();

        // Act: reload and reopen the saved activity
        await Page.ReloadAsync();
        await activity.GetByTestId("activity-open-button").ClickAsync();

        // Assert: the saved order is restored
        await Expect(stepPlan.GetByTestId("step-name-text"))
            .ToHaveTextAsync(new[] { secondStep, firstStep });
    }

    [Fact]
    public async Task KeepStepCompletionChangesAfterReopeningMobileActivity()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        const string firstStep = "Put on walking shoes";
        const string secondStep = "Fill water bottle";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, activityName, today, firstStep, secondStep);

        await Page.SetViewportSizeAsync(390, 844);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();

        var stepPlan = Page.GetByRole(AriaRole.Region, new() { Name = "Stappenplan" });
        var checkboxes = stepPlan.GetByTestId("step-completion-checkbox");
        await Expect(checkboxes).ToHaveCountAsync(2);
        await Expect(checkboxes.Nth(0)).Not.ToBeCheckedAsync();
        await Expect(checkboxes.Nth(1)).Not.ToBeCheckedAsync();

        // Act: complete the first step and wait for its save response
        await Page.RunAndWaitForResponseAsync(
            () => checkboxes.Nth(0).ClickAsync(),
            response => response.Request.Method == "PUT"
                        && response.Url.Contains("/steps/")
                        && response.Url.EndsWith("/completion")
                        && response.Status == 204);

        // Assert: only the selected step is completed
        await Expect(checkboxes.Nth(0)).ToBeCheckedAsync();
        await Expect(checkboxes.Nth(1)).Not.ToBeCheckedAsync();
        await Expect(stepPlan.GetByTestId("step-name-text").Nth(0))
            .ToHaveCSSAsync("text-decoration-line", "line-through");

        // Act: leave, reload, and reopen the activity
        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();
        await Page.ReloadAsync();
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();

        // Assert: both saved states are restored from the server
        await Expect(checkboxes.Nth(0)).ToBeCheckedAsync();
        await Expect(checkboxes.Nth(1)).Not.ToBeCheckedAsync();

        // Act: mark the first step incomplete again
        await Page.RunAndWaitForResponseAsync(
            () => checkboxes.Nth(0).ClickAsync(),
            response => response.Request.Method == "PUT"
                        && response.Url.Contains("/steps/")
                        && response.Url.EndsWith("/completion")
                        && response.Status == 204);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();
        await Page.ReloadAsync();
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();

        // Assert: the first step is incomplete and the second remains unchanged
        await Expect(checkboxes.Nth(0)).Not.ToBeCheckedAsync();
        await Expect(checkboxes.Nth(1)).Not.ToBeCheckedAsync();
        await Expect(stepPlan.GetByTestId("step-name-text").Nth(0))
            .ToHaveCSSAsync("text-decoration-line", "none");
    }

    [Fact]
    public async Task KeepDeletedStepRemovedAfterReopeningActivity()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        const string deletedStep = "Put on walking shoes";
        const string remainingStep = "Fill water bottle";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, activityName, today, deletedStep, remainingStep);

        await Page.SetViewportSizeAsync(390, 844);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();

        var stepPlan = Page.GetByRole(AriaRole.Region, new() { Name = "Stappenplan" });
        var firstStep = stepPlan.GetByTestId("step-item").Nth(0);
        var optionsButton = firstStep.GetByRole(AriaRole.Button,
            new() { Name = $"Opties voor stap {deletedStep}" });
        var deleteButton = firstStep.GetByRole(AriaRole.Button,
            new() { Name = $"Verwijder stap {deletedStep}" });

        // Act: open and dismiss the step menu with the keyboard
        await optionsButton.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");

        // Assert: the action is reachable, and Escape returns focus to the step
        await Expect(deleteButton).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(deleteButton).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(deleteButton).ToBeHiddenAsync();
        await Expect(optionsButton).ToBeFocusedAsync();

        // Act: delete the selected step without a confirmation dialog
        await optionsButton.ClickAsync();
        await Page.RunAndWaitForResponseAsync(
            () => deleteButton.ClickAsync(),
            response => response.Request.Method == "DELETE"
                        && response.Url.Contains("/api/day-planning/activities/")
                        && response.Url.Contains("/steps/")
                        && response.Status == 204);

        // Assert: only the remaining step is shown immediately
        await Expect(stepPlan.GetByTestId("step-name-text"))
            .ToHaveTextAsync(new[] { remainingStep });
        await Expect(stepPlan.GetByTestId("step-count"))
            .ToHaveTextAsync("1 stap");

        // Act: leave, reload, and reopen the activity
        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();
        await Page.ReloadAsync();
        await activity.GetByTestId("mobile-activity-open-link").ClickAsync();

        // Assert: deletion was persisted by the API
        await Expect(stepPlan.GetByTestId("step-name-text"))
            .ToHaveTextAsync(new[] { remainingStep });
        await Expect(stepPlan.GetByTestId("step-count"))
            .ToHaveTextAsync("1 stap");
    }

    [Fact]
    public async Task RestoreOnlyTheLastDeletedStepAtItsVisiblePositionAfterReopeningActivity()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        const string first = "Check the weather";
        const string deleted = "Pack a snack";
        const string completed = "Fill water bottle";
        const string last = "Put on walking shoes";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, activityName, today, first, deleted, completed, last);

        await Page.SetViewportSizeAsync(390, 844);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName });
        var openActivity = activity.GetByTestId("mobile-activity-open-link");
        await openActivity.ClickAsync();

        var stepPlan = Page.GetByRole(AriaRole.Region, new() { Name = "Stappenplan" });
        var names = stepPlan.GetByTestId("step-name-text");
        var checkboxes = stepPlan.GetByTestId("step-completion-checkbox");
        var message = Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Verwijderde stap" });
        var undo = Page.GetByRole(AriaRole.Button, new() { Name = "Ongedaan maken" });
        await Expect(names).ToHaveTextAsync(new[] { first, deleted, completed, last });
        await Page.RunAndWaitForResponseAsync(
            () => checkboxes.Nth(2).ClickAsync(),
            response => response.Request.Method == "PUT"
                        && response.Url.Contains("/steps/")
                        && response.Url.EndsWith("/completion")
                        && response.Status == 204);
        await Expect(checkboxes.Nth(2)).ToBeCheckedAsync();

        // Act: the first deletion leaves the completed step at visible position 2 with SortOrder 3.
        await DeleteStepAsync(deleted);
        await Expect(names).ToHaveTextAsync(new[] { first, completed, last });
        await Expect(message).ToHaveTextAsync($"Verwijderde stap ‘{deleted}’.");
        await Expect(undo).ToBeVisibleAsync();

        await DeleteStepAsync(completed);
        await Expect(names).ToHaveTextAsync(new[] { first, last });
        await Expect(message).ToHaveTextAsync($"Verwijderde stap ‘{completed}’.");
        await undo.ClickAsync();

        // Assert: only the latest deletion is undone, both immediately and after a fresh load.
        await ExpectRestoredPlanAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();
        await Page.ReloadAsync();
        await openActivity.ClickAsync();
        await ExpectRestoredPlanAsync();

        async Task DeleteStepAsync(string name)
        {
            await stepPlan.GetByRole(AriaRole.Button, new() { Name = $"Opties voor stap {name}" })
                .ClickAsync();
            await stepPlan.GetByRole(AriaRole.Button, new() { Name = $"Verwijder stap {name}" })
                .ClickAsync();
        }

        async Task ExpectRestoredPlanAsync()
        {
            await Expect(names).ToHaveTextAsync(new[] { first, completed, last });
            await Expect(stepPlan.GetByTestId("step-count")).ToHaveTextAsync("3 stappen");
            await Expect(checkboxes.Nth(0)).Not.ToBeCheckedAsync();
            await Expect(checkboxes.Nth(1)).ToBeCheckedAsync();
            await Expect(checkboxes.Nth(2)).Not.ToBeCheckedAsync();
            await Expect(Page.GetByTestId("snackbar-action")).ToHaveCountAsync(0);
        }
    }

    [Fact]
    public async Task KeepEditedActivityInDesktopDetailsAfterReload()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var tomorrow = today.AddDays(1);
        var originalName = $"Morning walk {Guid.NewGuid():N}";
        var editedName = $"Evening walk {Guid.NewGuid():N}";
        const string editedDescription = "Bring a jacket";

        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, originalName, today);
        await Page.SetViewportSizeAsync(1440, 900);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var activity = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = originalName });

        // Act
        await activity.GetByTestId("activity-open-button").ClickAsync();
        var detailsPanel = Page.GetByTestId("activity-details-panel");
        await detailsPanel.GetByRole(AriaRole.Button, new() { Name = "Bewerken" })
            .ClickAsync();
        await Expect(Page.GetByTestId("activity-form-panel")).ToBeVisibleAsync();
        await Page.GetByTestId("activity-name").FillAsync(editedName);
        await Page.GetByTestId("activity-description")
            .FillAsync(editedDescription);
        await Page.GetByTestId("activity-date")
            .FillAsync(tomorrow.ToString("yyyy-MM-dd"));
        await Page.GetByTestId("activity-time-block")
            .SelectOptionAsync(new SelectOptionValue { Label = "Middag" });
        await Page.GetByTestId("activity-important").CheckAsync();

        await Page.RunAndWaitForResponseAsync(
            () => Page.GetByTestId("update-activity-button").ClickAsync(),
            response => response.Request.Method == "PUT"
                        && response.Url.Contains("/api/day-planning/activities/")
                        && response.Status == 204);

        // Assert: the update appears on its new day and in its new time block
        await Expect(detailsPanel.GetByTestId("activity-detail-name"))
            .ToHaveTextAsync(editedName);
        await Expect(Page.GetByTestId("selected-date"))
            .ToHaveTextAsync(ExpectedDateLabel(tomorrow));
        var midday = Page.GetByRole(AriaRole.Region, new() { Name = "Middag" });
        var editedActivity = midday.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = editedName });
        await Expect(editedActivity).ToBeVisibleAsync();
        await Expect(editedActivity.GetByTestId("activity-important-flag"))
            .ToBeVisibleAsync();

        // Act: reload the activity's new day
        await Page.ReloadAsync();

        // Assert: the saved activity and its details remain
        await Expect(Page).ToHaveURLAsync(
            $"{BaseUrl}/dayplanning?date={tomorrow:yyyy-MM-dd}");
        await Expect(Page.GetByTestId("selected-date"))
            .ToHaveTextAsync(ExpectedDateLabel(tomorrow));
        await Expect(editedActivity).ToBeVisibleAsync();
        await Expect(editedActivity.GetByTestId("activity-important-flag"))
            .ToBeVisibleAsync();
        await editedActivity.GetByTestId("activity-open-button").ClickAsync();
        await Expect(detailsPanel.GetByTestId("activity-detail-name"))
            .ToHaveTextAsync(editedName);
        await Expect(detailsPanel.GetByTestId("activity-detail-description"))
            .ToHaveTextAsync(editedDescription);
        await Expect(detailsPanel.GetByTestId("activity-detail-date"))
            .ToContainTextAsync(tomorrow.ToString(
                "d MMMM yyyy", CultureInfo.GetCultureInfo("nl-BE")));
        await Expect(detailsPanel.GetByTestId("activity-detail-time-block"))
            .ToContainTextAsync("Middag");
        await Expect(detailsPanel.GetByTestId("activity-detail-importance"))
            .ToBeVisibleAsync();
        await Expect(detailsPanel.Locator("input, textarea, select"))
            .ToHaveCountAsync(0);
    }

    [Fact]
    public async Task DeleteActivityFromDesktopDetailsOnlyAfterConfirmation()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var selectedName = $"Morning walk {Guid.NewGuid():N}";
        var otherName = $"Read a book {Guid.NewGuid():N}";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, selectedName, today);
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, otherName, today);
        await Page.SetViewportSizeAsync(1440, 900);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var selected = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = selectedName });
        var other = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = otherName });

        // Act: open the activity and cancel deletion
        await selected.GetByTestId("activity-open-button").ClickAsync();
        var detailsPanel = Page.GetByTestId("activity-details-panel");
        await detailsPanel.GetByTestId("activity-detail-delete-button").ClickAsync();

        // Assert: confirmation is shown before deletion
        await Expect(Page.GetByRole(AriaRole.Alertdialog)).ToBeVisibleAsync();
        await Page.GetByTestId("cancel-delete-button").ClickAsync();
        await Expect(detailsPanel).ToBeVisibleAsync();
        await Expect(selected).ToBeVisibleAsync();

        // Act: confirm deletion
        await detailsPanel.GetByTestId("activity-detail-delete-button").ClickAsync();
        /* Begin vóór de klik naar de DELETE-response te luisteren, zodat ook een snel
         serverantwoord wordt opgevangen. De test wacht op dat antwoord voordat hij verdergaat. */
        await Page.RunAndWaitForResponseAsync(
            () => Page.GetByTestId("confirm-delete-button").ClickAsync(),
            response => response.Request.Method == "DELETE"
                        && response.Url.Contains("/api/day-planning/activities/")
                        && response.Status == 204);

        // Assert: only the selected activity disappeared
        await Expect(detailsPanel).ToHaveCountAsync(0);
        await Expect(Page.Locator(".day-planning-view.has-side-panel"))
            .ToHaveCountAsync(0);
        await Expect(selected).ToHaveCountAsync(0);
        await Expect(other).ToBeVisibleAsync();

        // Act: reopen the planning
        await Page.ReloadAsync();

        // Assert: deletion persisted
        await Expect(selected).ToHaveCountAsync(0);
        await Expect(other).ToBeVisibleAsync();
    }

    [Fact]
    public async Task KeepMobileActivityCompletionChangesAfterReload()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activityName = $"Morning walk {Guid.NewGuid():N}";
        await DayPlanningTestData.SeedMorningActivityAsync(
            environment, activityName, today);
        await Page.SetViewportSizeAsync(390, 844);
        await LogInToDayPlanningAsync();

        var morning = Page.GetByRole(AriaRole.Region, new() { Name = "Ochtend" });
        var row = morning.GetByTestId("planned-activity-row")
            .Filter(new() { HasText = activityName }); // houd alleen de rij over waarvan de tekst activityName bevat
        var toggle = row.GetByTestId("activity-completion-toggle");
        var name = row.GetByTestId("planned-activity-name");

        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "false");

        // Act: complete
        await toggle.ClickAsync();

        // Assert: visible immediately and retained after reload
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(name).ToHaveCSSAsync("text-decoration-line", "line-through");
        await Page.ReloadAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(name).ToHaveCSSAsync("text-decoration-line", "line-through");

        // Act: reopen from the mobile details page
        await row.GetByTestId("mobile-activity-open-link").ClickAsync();
        var detailsToggle = Page.GetByTestId("activity-detail-completion-toggle");
        await Expect(detailsToggle).ToHaveAttributeAsync("aria-pressed", "true");
        await detailsToggle.GetByText("Activiteit voltooid").ClickAsync();
        await Expect(detailsToggle).ToHaveAttributeAsync("aria-pressed", "false");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Terug naar dagplanning" })
            .ClickAsync();

        // Assert: visible immediately and retained after reload
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(name).ToHaveCSSAsync("text-decoration-line", "none");
        await Page.ReloadAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(name).ToHaveCSSAsync("text-decoration-line", "none");
    }

    [Fact]
    public async Task CloseDesktopActivityFormPanelAndRestoreTriggerFocus()
    {
        // Arrange
        await DayPlanningTestData.EnsureTimeBlocksAsync(environment);
        await Page.SetViewportSizeAsync(1440, 900);
        await LogInToDayPlanningAsync();

        var addButton = Page.GetByTestId("global-add-activity-button");
        await addButton.ClickAsync();
        var formPanel = Page.GetByTestId("activity-form-panel");
        await Expect(formPanel).ToBeVisibleAsync();
        await Expect(formPanel.GetByRole(AriaRole.Heading, new() { Name = "Activiteit toevoegen" }))
            .ToBeFocusedAsync();

        // Act
        await formPanel.GetByRole(AriaRole.Button, new() { Name = "Sluiten" })
            .ClickAsync();

        // Assert
        await Expect(formPanel).ToHaveCountAsync(0);
        await Expect(addButton).ToBeFocusedAsync();
    }

    /// <summary>
    /// Signs in with the E2E user and follows the return URL to the day plan.
    /// </summary>
    private async Task LogInToDayPlanningAsync()
    {
        await Page.GotoAsync($"{BaseUrl}/login?returnUrl=%2Fdayplanning");
        await Page.GetByPlaceholder("Email")
            .FillAsync(E2ETestEnvironment.UserEmail);
        await Page.GetByPlaceholder("Password")
            .FillAsync(E2ETestEnvironment.UserPassword);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Login" })
            .ClickAsync();
    }

    /// <summary>
    /// Formats the selected-day label using the Dutch (Belgium) locale used by the UI.
    /// </summary>
    /// <param name="date">The selected day to display.</param>
    private static string ExpectedDateLabel(DateOnly date)
    {
        var culture = CultureInfo.GetCultureInfo("nl-BE");
        var text = date.ToString("dddd d MMMM", culture);
        return $"{char.ToUpper(text[0], culture)}{text[1..]}";
    }
}
