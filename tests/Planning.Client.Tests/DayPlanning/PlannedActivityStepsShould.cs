using System.Net;
using AngleSharp.Dom;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.PlannedActivities;
using Shouldly;

namespace Planning.Client.Tests.DayPlanning;

public partial class PlannedActivityStepsShould : BunitContext
{
    public PlannedActivityStepsShould()
    {
        var module = JSInterop.SetupModule("./js/actionSnackbar.js");
        module.SetupVoid("observe", _ => true).SetVoidResult();
        module.SetupVoid("disconnect", _ => true).SetVoidResult();
        JSInterop.SetupVoid("BitBlazorUI.Sortable.register", _ => true).SetVoidResult();
        JSInterop.SetupVoid("BitBlazorUI.Sortable.configure", _ => true).SetVoidResult();
        JSInterop.SetupVoid("BitBlazorUI.Sortable.unregister", _ => true).SetVoidResult();
    }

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

    [Fact]
    public void ShowStoredCompletionStatesWithAccessibleCheckboxes()
    {
        // Arrange
        RegisterClient();
        var activity = ActivityWithSteps(firstCompleted: true);

        // Act
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));

        // Assert
        var rows = cut.FindAll("[data-testid='step-item']");
        rows.Count.ShouldBe(2);

        var firstLabel = rows[0].QuerySelector("label[data-testid='step-row-label']")!;
        firstLabel.TextContent.ShouldContain("Gather notes");
        firstLabel.QuerySelector("input[type='checkbox'][data-testid='step-completion-checkbox']")!
            .HasAttribute("checked").ShouldBeTrue();
        rows[0].QuerySelector("[data-testid='step-name-text']")!
            .ClassList.Contains("step-name-completed").ShouldBeTrue();

        var secondLabel = rows[1].QuerySelector("label[data-testid='step-row-label']")!;
        secondLabel.TextContent.ShouldContain("Draft outline");
        secondLabel.QuerySelector("input[type='checkbox'][data-testid='step-completion-checkbox']")!
            .HasAttribute("checked").ShouldBeFalse();
    }

    [Fact]
    public async Task MoveStepImmediatelyAndSaveItsOneBasedPosition()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose; // zet bUnits nagebootste JavaScript-omgeving in een tolerante stand. Als BitSortable tijdens het renderen een JS-functie aanroept waarvoor de test geen gedrag heeft ingesteld, geeft bUnit een standaardwaarde terug. In de standaardstand (Strict) zou zo’n onverwachte aanroep de test laten falen. Loose bewijst dus niet dat de sleepinteractie in de browser werkt; het laat deze componenttest zich op de opslagtoestand richten.
        var client = RegisterClient();
        var pendingSave = new TaskCompletionSource<ClientResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.MoveStepAsync(101, 12, 1, Arg.Any<CancellationToken>())
            .Returns(pendingSave.Task);
        var activity = ActivityWithSteps(firstCompleted: true);
        
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));
        var sortable = cut.FindComponent<BitSortable<PlannedActivityStepDto>>();

        // Act
        var moveTask = cut.InvokeAsync(() => sortable.Instance.MoveAsync(activity.Steps[1], 0));

        // Assert: the new order is visible before saving finishes
        await cut.WaitForAssertionAsync(() =>
        {
            StepNames(cut).ShouldBe(["Draft outline", "Gather notes"]);
            _ = client.Received(1).MoveStepAsync(101, 12, 1, Arg.Any<CancellationToken>());
        });

        pendingSave.SetResult(new ClientResult(HttpStatusCode.NoContent));
        (await moveTask).ShouldBeTrue();
        StepNames(cut).ShouldBe(["Draft outline", "Gather notes"]);
        cut.FindAll("[data-testid='step-completion-checkbox']")
            .Select(checkbox => checkbox.IsChecked())
            .ShouldBe([false, true]);
        cut.FindAll("[data-testid='step-reorder-error']").ShouldBeEmpty();
    }

    [Fact]
    public async Task RestoreSavedOrderAndShowErrorWhenMoveFails()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var client = RegisterClient();
        var pendingSave = new TaskCompletionSource<ClientResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.MoveStepAsync(101, 12, 1, Arg.Any<CancellationToken>())
            .Returns(pendingSave.Task);
        var activity = ActivityWithSteps();
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));
        var sortable = cut.FindComponent<BitSortable<PlannedActivityStepDto>>();

        // Act
        var moveTask = cut.InvokeAsync(() => sortable.Instance.MoveAsync(activity.Steps[1], 0));
        await cut.WaitForAssertionAsync(() =>
            StepNames(cut).ShouldBe(["Draft outline", "Gather notes"]));
        pendingSave.SetResult(new ClientResult(HttpStatusCode.InternalServerError, "Move failed."));

        // Assert
        (await moveTask).ShouldBeFalse();
        StepNames(cut).ShouldBe(["Gather notes", "Draft outline"]);
        cut.Find("[data-testid='step-reorder-error'][role='alert']")
            .TextContent.ShouldContain("Volgorde opslaan is niet gelukt.");
        cut.FindAll("[data-testid='step-reorder-error'], [data-testid='step-list']")
            .Select(element => element.GetAttribute("data-testid"))
            .ShouldBe(["step-reorder-error", "step-list"]);
    }

    [Fact]
    public async Task KeepNewActivityStepOrderWhenPreviousMoveCompletesLate()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var client = RegisterClient();
        var pendingSave = new TaskCompletionSource<ClientResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.MoveStepAsync(101, 12, 1, Arg.Any<CancellationToken>())
            .Returns(pendingSave.Task);
        var activity = ActivityWithSteps();
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));
        var sortable = cut.FindComponent<BitSortable<PlannedActivityStepDto>>();

        // Act
        var moveTask = cut.InvokeAsync(() => sortable.Instance.MoveAsync(activity.Steps[1], 0));
        await cut.WaitForAssertionAsync(() =>
            _ = client.Received(1).MoveStepAsync(101, 12, 1, Arg.Any<CancellationToken>()));

        var nextActivity = ActivityWithSteps();
        nextActivity.Id = 202;
        nextActivity.Steps[0].Name = "Review notes";
        nextActivity.Steps[1].Name = "File report";
        cut.Render(parameters => parameters.Add(component => component.Activity, nextActivity));
        pendingSave.SetResult(new ClientResult(HttpStatusCode.NoContent));
        await moveTask;

        // Assert
        StepNames(cut).ShouldBe(["Review notes", "File report"]);
        cut.FindAll("[data-testid='step-reorder-error']").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void SaveCheckedAndUncheckedStatusForOnlySelectedStep(bool initialStatus, bool updatedStatus)
    {
        // Arrange
        var client = RegisterClient();
        var activity = ActivityWithSteps(firstCompleted: initialStatus, secondCompleted: initialStatus);

        client.SetStepCompletionAsync(101, 11, updatedStatus, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ClientResult(HttpStatusCode.NoContent)));

        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));

        // Act
        cut.FindAll("[data-testid='step-completion-checkbox']")[0]
            .Change(updatedStatus);

        // Assert
        cut.WaitForAssertion(() =>
        {
            _ = client.Received(1).SetStepCompletionAsync(
                101, 11, updatedStatus, Arg.Any<CancellationToken>());

            var checkboxes = cut.FindAll("[data-testid='step-completion-checkbox']");
            checkboxes[0].HasAttribute("checked").ShouldBe(updatedStatus);
            checkboxes[1].HasAttribute("checked").ShouldBe(initialStatus);
        });
    }

    [Fact]
    public async Task KeepSavedStatusWhileCompletionIsPending()
    {
        // Arrange
        var client = RegisterClient();

        var pendingSave = new TaskCompletionSource<ClientResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        client.SetStepCompletionAsync(101, 11, true, Arg.Any<CancellationToken>())
            .Returns(pendingSave.Task);

        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, ActivityWithSteps()));

        // Act
        var changeTask = cut.FindAll("[data-testid='step-completion-checkbox']")[0]
            .ChangeAsync(new ChangeEventArgs { Value = true });

        // Assert
        await cut.WaitForAssertionAsync(() =>
        {
            var checkboxes = cut.FindAll("[data-testid='step-completion-checkbox']");
            checkboxes[0].HasAttribute("checked").ShouldBeFalse();
            checkboxes[0].HasAttribute("disabled").ShouldBeTrue();
            checkboxes[1].HasAttribute("disabled").ShouldBeFalse();
            cut.FindAll("[data-testid='step-completion-spinner']").Count.ShouldBe(1);
        });

        pendingSave.SetResult(new ClientResult(HttpStatusCode.NoContent));

        await changeTask;

        cut.FindAll("[data-testid='step-completion-checkbox']")[0]
            .HasAttribute("checked").ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ShowInlineErrorAndRestoreLastSavedStatusWhenCompletionFails(
        bool initialStatus, bool requestedStatus)
    {
        // Arrange
        var client = RegisterClient();
        client.SetStepCompletionAsync(101, 11, requestedStatus, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new ClientResult(
                    HttpStatusCode.InternalServerError, "Save failed.")),
                Task.FromResult(new ClientResult(HttpStatusCode.NoContent)));

        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity,
                ActivityWithSteps(firstCompleted: initialStatus)));

        // Act
        cut.FindAll("[data-testid='step-completion-checkbox']")[0]
            .Change(requestedStatus);

        // Assert
        cut.WaitForAssertion(() =>
        {
            var checkboxes = cut.FindAll("[data-testid='step-completion-checkbox']");
            checkboxes[0].IsChecked().ShouldBe(initialStatus);
            checkboxes[1].HasAttribute("checked").ShouldBeFalse();
            var rows = cut.FindAll("[data-testid='step-item']");
            var error = rows[0].QuerySelector("[role='alert']").ShouldNotBeNull();
            error.TextContent.ShouldContain("Stap kon niet worden opgeslagen.");
            rows[1].QuerySelector("[role='alert']").ShouldBeNull();
            error.QuerySelector("[data-testid='retry-step-completion-button']").ShouldNotBeNull()
                .GetAttribute("aria-label").ShouldBe("Opnieuw opslaan: Gather notes");
        });

        // Act: retry the same change
        cut.Find("[data-testid='retry-step-completion-button']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            _ = client.Received(2).SetStepCompletionAsync(
                101, 11, requestedStatus, Arg.Any<CancellationToken>());
            cut.FindAll("[data-testid='step-completion-checkbox']")[0]
                .IsChecked().ShouldBe(requestedStatus);
            cut.FindAll("[role='alert']").ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task IgnoreLateCompletionResultAfterSwitchingActivity()
    {
        // Arrange
        var client = RegisterClient();
        var pendingSave = new TaskCompletionSource<ClientResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.SetStepCompletionAsync(101, 11, true, Arg.Any<CancellationToken>())
            .Returns(pendingSave.Task);
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, ActivityWithSteps()));

        // Act
        var changeTask = cut.FindAll("[data-testid='step-completion-checkbox']")[0]
            .ChangeAsync(new ChangeEventArgs { Value = true });
        var nextActivity = ActivityWithSteps(firstCompleted: false);
        nextActivity.Id = 202;
        cut.Render(parameters => parameters.Add(component => component.Activity,
            nextActivity));
        pendingSave.SetResult(new ClientResult(HttpStatusCode.NoContent));
        await changeTask;

        // Assert
        cut.FindAll("[data-testid='step-completion-checkbox']")[0]
            .HasAttribute("checked").ShouldBeFalse();
        cut.FindAll("[role='alert']").ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteCompletedStepOnlyAfterSuccessfulResponse()
    {
        // Arrange
        var client = RegisterClient();
        var pendingDelete = new TaskCompletionSource<ClientResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.DeleteStepAsync(101, 12, Arg.Any<CancellationToken>())
            .Returns(pendingDelete.Task);

        var activity = ActivityWithoutSteps();
        activity.Steps =
        [
            new PlannedActivityStepDto { Id = 13, Name = "Present slides", SortOrder = 3, IsCompleted = true },
            new PlannedActivityStepDto { Id = 11, Name = "Gather notes", SortOrder = 1 },
            new PlannedActivityStepDto { Id = 12, Name = "Draft outline", SortOrder = 2, IsCompleted = true }
        ];
        
        var countChanges = new List<(int ActivityId, int StepCount)>();
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity)
            .Add(component => component.OnStepCountChanged, change => countChanges.Add(change)));

        // Act
        var target = cut.FindAll("[data-testid='step-item']")[1];
        target.QuerySelector("[data-testid='delete-step-button']")!.Click();

        // Assert: the step remains until the server confirms deletion
        _ = client.Received(1).DeleteStepAsync(
            101, 12, Arg.Any<CancellationToken>());
        cut.FindAll("[data-testid='step-name-text']")
            .Select(name => name.TextContent.Trim())
            .ShouldBe(["Gather notes", "Draft outline", "Present slides"]);
        countChanges.ShouldBeEmpty();
        cut.FindAll(UndoButton).ShouldBeEmpty();

        // Act
        pendingDelete.SetResult(new ClientResult(HttpStatusCode.NoContent));

        // Assert
        await cut.WaitForAssertionAsync(() =>
        {
            var remainingRows = cut.FindAll("[data-testid='step-item']");
            remainingRows.Select(row => row.QuerySelector("[data-testid='step-name-text']")!
                    .TextContent.Trim())
                .ShouldBe(["Gather notes", "Present slides"]);
            remainingRows.Select(row => row.QuerySelector("[data-testid='step-completion-checkbox']")!
                    .HasAttribute("checked"))
                .ShouldBe([false, true]);
            
            cut.FindAll("[data-testid='step-number']")
                .Select(number => number.TextContent.Trim())
                .ShouldBe(["1", "2"]);
            cut.Find("[data-testid='step-count']").TextContent.ShouldContain("2 stappen");
            countChanges.ShouldBe([(101, 2)]);
            cut.Find("[role='status']").TextContent.ShouldContain("Draft outline");
            cut.Find(UndoButton).TextContent.Trim().ShouldBe("Ongedaan maken");
        });
    }

    [Fact]
    public void KeepStepVisibleAndOfferRetryWhenDeletionFails()
    {
        // Arrange
        var client = RegisterClient();
        var activity = ActivityWithGaps();
        client.DeleteStepAsync(101, 13, Arg.Any<CancellationToken>())
            .Returns(new ClientResult(HttpStatusCode.NoContent));
        client.DeleteStepAsync(101, 11, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new ClientResult(
                    HttpStatusCode.InternalServerError, "Delete failed.")),
                Task.FromResult(new ClientResult(HttpStatusCode.NoContent)));
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, activity));
        DeleteStepAtIndex(cut, 2);

        // Act
        var target = cut.FindAll("[data-testid='step-item']")[0];
        target.QuerySelector("[data-testid='delete-step-button']")!.Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            _ = client.Received(1).DeleteStepAsync(
                101, 11, Arg.Any<CancellationToken>());
            cut.FindAll("[data-testid='step-name-text']")
                .Select(name => name.TextContent.Trim())
                .ShouldBe(["Gather notes", "Draft outline"]);
            cut.Find("[role='status']").TextContent.ShouldContain("Present slides");
            cut.Find(UndoButton).HasAttribute("disabled").ShouldBeFalse();
            var rows = cut.FindAll("[data-testid='step-item']");
            var error = rows[0].QuerySelector("[role='alert']").ShouldNotBeNull();
            error.TextContent.ShouldContain("Stap kon niet worden verwijderd.");
            rows[1].QuerySelector("[role='alert']").ShouldBeNull();
            error.QuerySelector("[data-testid='retry-step-deletion-button']").ShouldNotBeNull()
                .GetAttribute("aria-label").ShouldBe("Opnieuw verwijderen: Gather notes");
            cut.Find("[data-testid='step-count']").TextContent.ShouldContain("2 stappen");
        });

        // Act: retry deleting the same step
        cut.Find("[data-testid='retry-step-deletion-button']").Click();

        // Assert
        cut.WaitForAssertion(() =>
        {
            _ = client.Received(2).DeleteStepAsync(
                101, 11, Arg.Any<CancellationToken>());
            cut.FindAll("[data-testid='step-name-text']")
                .Select(name => name.TextContent.Trim())
                .ShouldBe(["Draft outline"]);
            cut.FindAll("[role='alert']").ShouldBeEmpty();
            cut.Find("[data-testid='step-count']").TextContent.ShouldContain("1 stap");
        });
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

    /// <summary>
    /// Registers a substitutable day-planning client in the component's service container.
    /// </summary>
    /// <returns>The same client instance used by rendered components.</returns>
    private IDayPlanningClient RegisterClient()
    {
        var client = Substitute.For<IDayPlanningClient>();
        Services.AddSingleton(client);
        return client;
    }

    private static string[] StepNames(IRenderedComponent<PlannedActivitySteps> cut) =>
        cut.FindAll("[data-testid='step-name-text']")
            .Select(name => name.TextContent.Trim())
            .ToArray();

    /// <summary>
    /// Creates an activity with two ordered steps for completion-state scenarios.
    /// </summary>
    /// <param name="firstCompleted">The initial completion state of step 11.</param>
    /// <param name="secondCompleted">The initial completion state of step 12.</param>
    private static PlannedActivityDetailsDto ActivityWithSteps(
        bool firstCompleted = false, bool secondCompleted = false)
    {
        var activity = ActivityWithoutSteps();
        activity.Steps =
        [
            new PlannedActivityStepDto
            {
                Id = 11, Name = "Gather notes", SortOrder = 1,
                IsCompleted = firstCompleted
            },
            new PlannedActivityStepDto
            {
                Id = 12, Name = "Draft outline", SortOrder = 2,
                IsCompleted = secondCompleted
            }
        ];
        return activity;
    }

    /// <summary>
    /// Creates the fixed activity used as a baseline for component tests.
    /// </summary>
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
