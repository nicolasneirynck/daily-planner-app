using System.Net;
using AngleSharp.Dom;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using NSubstitute;
using Planning.Client.DayPlanning;
using Planning.Client.Http;
using Planning.Shared.PlannedActivities;
using Shouldly;
using Steps = Bunit.IRenderedComponent<Planning.Client.DayPlanning.PlannedActivitySteps>;

namespace Planning.Client.Tests.DayPlanning;

public partial class PlannedActivityStepsShould
{
    private const string UndoButton = "[data-testid='snackbar-action']";
    private const string DismissButton = "[data-testid='snackbar-dismiss']";
    private const string DeleteButton = "[data-testid='delete-step-button']";
    private const string Checkbox = "[data-testid='step-completion-checkbox']";
    private const string AddButton = "[data-testid='add-step-button']";
    private const int RestoredStepId = 18;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestoreDeletedStepAtItsVisiblePositionAndPreserveCompletionWhenSortOrdersContainGaps(bool completed)
    {
        // Arrange
        var client = RegisterUndoClient();
        var counts = new List<(int, int)>();
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(component => component.Activity, ActivityWithGaps(completed))
            .Add(component => component.OnStepCountChanged, change => counts.Add(change)));
        
        DeleteStepAtIndex(cut, 1);

        // Act
        cut.Find(UndoButton).Click();

        // Assert
        _ = client.Received(1).RestoreStepAsync(101, Arg.Is<RestoreStepRequest>(request =>
            request.Name == "Draft outline" && request.IsCompleted == completed && request.TargetPosition == 2),
            Arg.Any<CancellationToken>());
        StepNames(cut).ShouldBe(["Gather notes", "Draft outline", "Present slides"]);
        cut.FindAll(Checkbox).Select(box => box.IsChecked()).ShouldBe([false, completed, true]);
        counts.ShouldBe([(101, 2), (101, 3)]);
        cut.FindAll(UndoButton).ShouldBeEmpty();
        _ = client.DidNotReceive().GetActivityAsync(101, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void UseServerAssignedIdAfterRestoringStep()
    {
        // Arrange
        var client = RegisterUndoClient();
        var cut = RenderStepPlanAndDeleteFirstStep();
        cut.Find(UndoButton).Click();

        // Act
        cut.FindAll(Checkbox)[0].Change(true);

        // Assert
        _ = client.Received(1).SetStepCompletionAsync(101, RestoredStepId, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void DismissUndoWithoutRestoringDeletedStep()
    {
        // Arrange
        var client = RegisterUndoClient();
        var cut = RenderStepPlanAndDeleteFirstStep();

        // Act
        cut.Find(DismissButton).Click();

        // Assert
        cut.FindAll(UndoButton).ShouldBeEmpty();
        StepNames(cut).ShouldBe(["Draft outline"]);
        _ = client.DidNotReceiveWithAnyArgs().RestoreStepAsync(default, default!);
        _ = client.DidNotReceiveWithAnyArgs().GetActivityAsync(default);
    }

    [Fact]
    public void OfferUndoOnlyForTheMostRecentSuccessfulDeletion()
    {
        // Arrange
        RegisterUndoClient();
        var cut = RenderStepPlanAndDeleteFirstStep();

        // Act
        DeleteStepAtIndex(cut, 0);
        cut.Find("[role='status']").TextContent.ShouldContain("Draft outline");
        cut.FindAll(UndoButton).ShouldHaveSingleItem().Click();

        // Assert
        StepNames(cut).ShouldBe(["Draft outline"]);
        cut.FindAll(UndoButton).ShouldBeEmpty();
    }

    [Fact]
    public async Task KeepUndoAvailableAfterReorderingRemainingSteps()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        
        const int activityId = 101;
        const int presentSlidesId = 13;
        
        var client = RegisterUndoClient();
        client.MoveStepAsync(activityId, presentSlidesId, 1, Arg.Any<CancellationToken>())
            .Returns(new ClientResult(HttpStatusCode.NoContent));
        
        var activity = ActivityWithGaps();
        
        var cut = Render<PlannedActivitySteps>(parameters => parameters.Add(c => c.Activity, activity));
       
        // Delete "Draft outline" from the second position.
        DeleteStepAtIndex(cut, 1);
        
        var sortable = cut.FindComponent<BitSortable<PlannedActivityStepDto>>();
        var presentSlides = activity.Steps.Single(step => step.Id == presentSlidesId);

        // Act: move "Present slides" to the first position. (MoveAsync roept op zijn beurt de MoveStepAsync aan)
        var moveAccepted = await cut.InvokeAsync(
            () => sortable.Instance.MoveAsync(presentSlides, 0));

        // Assert
        
        moveAccepted.ShouldBeTrue();
        StepNames(cut).ShouldBe(["Present slides", "Gather notes"]);
        
        // Act: undo the previous deletion.
        cut.Find(UndoButton).Click();
        
        // Assert
        StepNames(cut).ShouldBe(
            ["Present slides", "Draft outline", "Gather notes"]);
    }

    [Fact]
    public void UseNewOperationIdForEachRestoration()
    {
        // Arrange
        var client = RegisterUndoClient();
        var cut = RenderStepPlanAndDeleteFirstStep();

        // Act
        cut.Find(UndoButton).Click();
        DeleteStepAtIndex(cut, 0);
        cut.Find(UndoButton).Click();

        // Assert
        var ids = GetReceivedRestoreRequests(client).Select(request => request.OperationId).ToArray();
        ids.Length.ShouldBe(2);
        ids.ShouldNotContain(Guid.Empty);
        ids[0].ShouldNotBe(ids[1]);
    }

    [Fact]
    public void ClearUndoWhenSwitchingActivity()
    {
        // Arrange
        RegisterUndoClient();
        var cut = RenderStepPlanAndDeleteFirstStep();
        cut.Find(UndoButton);

        // Act
        var next = ActivityWithoutSteps();
        next.Id = 202;
        cut.Render(parameters => parameters.Add(c => c.Activity, next));

        // Assert
        cut.FindAll(UndoButton).ShouldBeEmpty();
        StepNames(cut).ShouldBeEmpty();
    }

    [Fact]
    public void KeepUndoAvailableWhenRestorationIsRejected()
    {
        // Arrange
        var client = RegisterUndoClient();
        client.RestoreStepAsync(101, Arg.Any<RestoreStepRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ClientResult<PlannedActivityStepDto>(HttpStatusCode.BadRequest, null));
        
        var cut = RenderStepPlanAndDeleteFirstStep();

        // Act
        cut.Find(UndoButton).Click();

        // Assert
        StepNames(cut).ShouldBe(["Draft outline"]);
        cut.Find("[data-testid='step-count']").TextContent.ShouldContain("1 stap");
        cut.Find("[role='alert']").TextContent.ShouldContain("Stap kon niet worden hersteld");
        cut.Find(UndoButton).HasAttribute("disabled").ShouldBeFalse();
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void ReuseOperationIdAfterUnconfirmedRestoration()
    {
        // Arrange
        var client = RegisterUndoClient();
        client.RestoreStepAsync(101, Arg.Any<RestoreStepRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new HttpRequestException(), call => Created(call.Arg<RestoreStepRequest>()));
        
        var cut = RenderStepPlanAndDeleteFirstStep();

        // Act
        cut.Find(UndoButton).Click();

        // Assert
        var first = GetReceivedRestoreRequests(client).Single();
        var original = (first.OperationId, first.Name, first.IsCompleted, first.TargetPosition);
        cut.Find("[role='alert']").TextContent.ShouldContain("niet worden bevestigd");
        cut.Find("[role='status']").TextContent.ShouldContain("Gather notes");
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeTrue();
        cut.Find(DeleteButton).HasAttribute("disabled").ShouldBeTrue();
        cut.Find(Checkbox).HasAttribute("disabled").ShouldBeFalse();
        cut.Find(UndoButton).HasAttribute("disabled").ShouldBeFalse();

        // Act: retry manually
        cut.Find(UndoButton).Click();

        // Assert
        var requests = GetReceivedRestoreRequests(client);
        requests.Length.ShouldBe(2);
        requests[0].OperationId.ShouldNotBe(Guid.Empty);
        var retry = requests[1];
        (retry.OperationId, retry.Name, retry.IsCompleted, retry.TargetPosition).ShouldBe(original);
        StepNames(cut).ShouldBe(["Gather notes", "Draft outline"]);
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.FindAll(UndoButton).ShouldBeEmpty();
    }

    [Fact]
    public void ReloadCurrentStepsWhenRestorationWasAlreadyProcessed()
    {
        // Arrange
        var client = RegisterUndoClient();
        ConfigureSuccessfulRestoreReplay(client);
        
        var current = ActivityWithGaps(true);
        current.Steps[1].Id = RestoredStepId;
        
        client.GetActivityAsync(101, Arg.Any<CancellationToken>())
            .Returns(new ClientResult<PlannedActivityDetailsDto>(HttpStatusCode.OK, current));
        
        var counts = new List<(int, int)>();
        var cut = Render<PlannedActivitySteps>(parameters => parameters
            .Add(c => c.Activity, ActivityWithSteps())
            .Add(c => c.OnStepCountChanged, change => counts.Add(change)));
        
        DeleteStepAtIndex(cut, 0);

        // Act
        cut.Find(UndoButton).Click();

        // Assert
        StepNames(cut).ShouldBe(["Gather notes", "Draft outline", "Present slides"]);
        cut.FindAll(Checkbox).Select(box => box.IsChecked()).ShouldBe([false, true, true]);
        counts.ShouldBe([(101, 1), (101, 3)]);
        cut.FindAll(UndoButton).ShouldBeEmpty();
    }

    [Fact]
    public void ReloadStepsWhenDismissingUnconfirmedRestoration()
    {
        // Arrange
        var client = RegisterUndoClient();
        
        client.RestoreStepAsync(101, Arg.Any<RestoreStepRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<ClientResult<PlannedActivityStepDto>>(new TaskCanceledException()));
        client.GetActivityAsync(101, Arg.Any<CancellationToken>())
            .Returns(new ClientResult<PlannedActivityDetailsDto>(HttpStatusCode.OK, ActivityWithSteps()));
        
        var cut = RenderStepPlanAndDeleteFirstStep();
        
        cut.Find(UndoButton).Click();
        _ = client.DidNotReceiveWithAnyArgs().GetActivityAsync(default);

        // Act
        cut.Find(DismissButton).Click();

        // Assert
        _ = client.Received(1).GetActivityAsync(101, Arg.Any<CancellationToken>());
        GetReceivedRestoreRequests(client).Length.ShouldBe(1);
        cut.FindAll(UndoButton).ShouldBeEmpty();
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        StepNames(cut).ShouldBe(["Gather notes", "Draft outline"]);
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OfferReloadWhenSynchronizationFails(bool replay)
    {
        // Arrange
        var client = RegisterUndoClient();
        if (replay)
            ConfigureSuccessfulRestoreReplay(client);
        else
            client.RestoreStepAsync(101, Arg.Any<RestoreStepRequest>(), Arg.Any<CancellationToken>())
                .Returns(new ClientResult<PlannedActivityStepDto>(HttpStatusCode.InternalServerError, null));
        
        client.GetActivityAsync(101, Arg.Any<CancellationToken>()).Returns(
            new ClientResult<PlannedActivityDetailsDto>(HttpStatusCode.ServiceUnavailable, null),
            new ClientResult<PlannedActivityDetailsDto>(HttpStatusCode.OK, ActivityWithSteps()));
        var cut = RenderStepPlanAndDeleteFirstStep();

        // Act
        cut.Find(UndoButton).Click();
        if (!replay)
            cut.Find(DismissButton).Click();

        // Assert
        cut.FindAll(UndoButton).ShouldBeEmpty();
        cut.Find("[role='alert']").TextContent.ShouldContain("Opnieuw laden");
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeTrue();
        cut.Find(DeleteButton).HasAttribute("disabled").ShouldBeTrue();
        cut.Find(Checkbox).HasAttribute("disabled").ShouldBeFalse();

        // Act
        cut.Find("[data-testid='reload-steps-button']").Click();

        // Assert
        StepNames(cut).ShouldBe(["Gather notes", "Draft outline"]);
        GetReceivedRestoreRequests(client).Length.ShouldBe(1);
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task IgnoreLateRestorationAfterSwitchingActivity()
    {
        // Arrange
        var client = RegisterUndoClient();
        var pending = PendingRestore(client);
        var cut = RenderStepPlanAndDeleteFirstStep();
        var restore = cut.Find(UndoButton).ClickAsync(new MouseEventArgs());

        // Act
        var next = ActivityWithoutSteps();
        next.Id = 202;
        cut.Render(parameters => parameters.Add(c => c.Activity, next));
        pending.SetResult(Created(GetReceivedRestoreRequests(client).Single()));
        await restore;

        // Assert
        StepNames(cut).ShouldBeEmpty();
        cut.FindAll(UndoButton).ShouldBeEmpty();
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeFalse();
    }

    private static void ConfigureSuccessfulRestoreReplay(IDayPlanningClient client)
    {
        client.RestoreStepAsync(
                101,
                Arg.Any<RestoreStepRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var request = call.Arg<RestoreStepRequest>();
                var response = Created(request);

                return response with { StatusCode = HttpStatusCode.OK };
            });
    }

    private static TaskCompletionSource<ClientResult<PlannedActivityStepDto>> PendingRestore(IDayPlanningClient client)
    {
        var pending = new TaskCompletionSource<ClientResult<PlannedActivityStepDto>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.RestoreStepAsync(101, Arg.Any<RestoreStepRequest>(), Arg.Any<CancellationToken>())
            .Returns(pending.Task);
        return pending;
    }

    [Fact]
    public async Task BlockStructuralChangesWhileRestorationIsPending()
    {
        // Arrange
        var client = RegisterUndoClient();
        var pending = PendingRestore(client);
        var cut = RenderStepPlanAndDeleteFirstStep();

        // Act
        var restore = cut.Find(UndoButton).ClickAsync(new MouseEventArgs());

        // Assert
        await cut.WaitForAssertionAsync(() => cut.Find(UndoButton).HasAttribute("disabled").ShouldBeTrue());
        cut.Find(DismissButton).HasAttribute("disabled").ShouldBeTrue();
        cut.Find("[role='status']").TextContent.ShouldContain("wordt hersteld");
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeTrue();
        cut.Find(DeleteButton).HasAttribute("disabled").ShouldBeTrue();
        cut.FindComponent<BitSortable<PlannedActivityStepDto>>().Instance.Disabled.ShouldBeTrue();
        StepNames(cut).ShouldBe(["Draft outline"]);
        pending.SetResult(Created(GetReceivedRestoreRequests(client).Single()));
        await restore;
        cut.Find(AddButton).HasAttribute("disabled").ShouldBeFalse();
    }

    [Theory]
    [InlineData("add")]
    [InlineData("delete")]
    [InlineData("move")]
    public async Task DisableUndoWhileStructuralChangesArePending(string action)
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var client = RegisterUndoClient();
        var activity = ActivityWithGaps();
        var cut = Render<PlannedActivitySteps>(parameters => parameters.Add(c => c.Activity, activity));
        DeleteStepAtIndex(cut, 1);
        var change = new TaskCompletionSource<ClientResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var addition = new TaskCompletionSource<ClientResult<PlannedActivityStepDto>>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        // Act
        Task pending;
        if (action == "add")
        {
            client.AddStepAsync(101, Arg.Any<AddPlannedActivityStepRequest>(), Arg.Any<CancellationToken>())
                .Returns(addition.Task);
            cut.Find(AddButton).Click();
            cut.Find("[data-testid='step-name']").Input("Review slides");
            pending = cut.Find("form").SubmitAsync();
        }
        else if (action == "delete")
        {
            client.DeleteStepAsync(101, 11, Arg.Any<CancellationToken>()).Returns(change.Task);
            pending = cut.FindAll(DeleteButton)[0].ClickAsync(new MouseEventArgs());
        }
        else
        {
            client.MoveStepAsync(101, 13, 1, Arg.Any<CancellationToken>()).Returns(change.Task);
            var sortable = cut.FindComponent<BitSortable<PlannedActivityStepDto>>();
            pending = cut.InvokeAsync(() => sortable.Instance.MoveAsync(activity.Steps.Single(s => s.Id == 13), 0));
        }

        // Assert
        await cut.WaitForAssertionAsync(() => cut.Find(UndoButton).HasAttribute("disabled").ShouldBeTrue());
        cut.FindAll(DeleteButton).ShouldAllBe(button => button.HasAttribute("disabled"));
        cut.FindAll(Checkbox).Select(box => box.HasAttribute("disabled")).ShouldBe([action == "delete", false]);
        change.SetResult(new ClientResult(HttpStatusCode.NoContent));
        addition.SetResult(new ClientResult<PlannedActivityStepDto>(HttpStatusCode.Created,
            new PlannedActivityStepDto { Id = 14, Name = "Review slides", SortOrder = 5 }));
        await pending;
        cut.Find(UndoButton).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task AllowCompletionChangesWhileRestorationIsPending()
    {
        // Arrange
        var client = RegisterUndoClient();
        var pending = PendingRestore(client);
        var cut = RenderStepPlanAndDeleteFirstStep();
        var restore = cut.Find(UndoButton).ClickAsync(new MouseEventArgs());

        // Act
        cut.Find(Checkbox).HasAttribute("disabled").ShouldBeFalse();
        cut.Find(Checkbox).Change(true);
        pending.SetResult(Created(GetReceivedRestoreRequests(client).Single()));
        await restore;

        // Assert
        _ = client.Received(1).SetStepCompletionAsync(101, 12, true, Arg.Any<CancellationToken>());
        cut.FindAll(Checkbox).Select(box => box.IsChecked()).ShouldBe([false, true]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PreserveConcurrentCompletionChangesWhenReloadingSteps(bool completionFinishesFirst)
    {
        // Arrange
        var client = RegisterUndoClient();
        ConfigureSuccessfulRestoreReplay(client);
        var reload = new TaskCompletionSource<ClientResult<PlannedActivityDetailsDto>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var save = new TaskCompletionSource<ClientResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.GetActivityAsync(101, Arg.Any<CancellationToken>()).Returns(reload.Task);
        client.SetStepCompletionAsync(101, 12, true, Arg.Any<CancellationToken>()).Returns(save.Task);
        var cut = RenderStepPlanAndDeleteFirstStep();
        var restore = cut.Find(UndoButton).ClickAsync(new MouseEventArgs());
        await cut.WaitForAssertionAsync(() =>
        {
            _ = client.Received(1).GetActivityAsync(101, Arg.Any<CancellationToken>());
        });

        // Act
        cut.Find(Checkbox).HasAttribute("disabled").ShouldBeFalse();
        var completion = cut.Find(Checkbox).ChangeAsync(new ChangeEventArgs { Value = true });
        if (completionFinishesFirst)
        {
            save.SetResult(new ClientResult(HttpStatusCode.NoContent));
            await completion;
        }

        reload.SetResult(new ClientResult<PlannedActivityDetailsDto>(HttpStatusCode.OK, ActivityWithSteps()));
        await restore;
        if (!completionFinishesFirst)
        {
            save.SetResult(new ClientResult(HttpStatusCode.NoContent));
            await completion;
        }

        // Assert
        cut.FindAll(Checkbox).Select(box => box.IsChecked()).ShouldBe([false, true]);
    }

    private IDayPlanningClient RegisterUndoClient()
    {
        var client = RegisterClient();
        client.DeleteStepAsync(101, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new ClientResult(HttpStatusCode.NoContent));
        client.RestoreStepAsync(101, Arg.Any<RestoreStepRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => Created(call.Arg<RestoreStepRequest>()));
        client.SetStepCompletionAsync(101, Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new ClientResult(HttpStatusCode.NoContent));
        return client;
    }

    private static ClientResult<PlannedActivityStepDto> Created(RestoreStepRequest request) =>
        new(HttpStatusCode.Created, new PlannedActivityStepDto
        {
            Id = RestoredStepId, Name = request.Name, SortOrder = request.TargetPosition, IsCompleted = request.IsCompleted
        });

    private static RestoreStepRequest[] GetReceivedRestoreRequests(
        IDayPlanningClient client)
    {
        const int requestArgumentIndex = 1;

        return client.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(client.RestoreStepAsync))
            .Select(call => (RestoreStepRequest)call.GetArguments()[requestArgumentIndex]!)
            .ToArray();
    }

    private Steps RenderStepPlanAndDeleteFirstStep()
    {
        var cut = Render<PlannedActivitySteps>(parameters => parameters.Add(c => c.Activity, ActivityWithSteps()));
        DeleteStepAtIndex(cut, 0);
        return cut;
    }

    private static void DeleteStepAtIndex(Steps cut, int index) => cut.FindAll(DeleteButton)[index].Click();

    private static PlannedActivityDetailsDto ActivityWithGaps(bool completed = false)
    {
        var activity = ActivityWithoutSteps();
        activity.Steps =
        [
            new PlannedActivityStepDto { Id = 13, Name = "Present slides", SortOrder = 4, IsCompleted = true },
            new PlannedActivityStepDto { Id = 11, Name = "Gather notes", SortOrder = 1 },
            new PlannedActivityStepDto { Id = 12, Name = "Draft outline", SortOrder = 3, IsCompleted = completed }
        ];
        return activity;
    }
}
