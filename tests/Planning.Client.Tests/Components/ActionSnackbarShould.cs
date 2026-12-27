using Planning.Client.Components;
using Shouldly;

namespace Planning.Client.Tests.Components;

public class ActionSnackbarShould : BunitContext
{
    private const string ExpandButton = "button[aria-expanded]";

    public ActionSnackbarShould()
    {
        var module = JSInterop.SetupModule("./js/actionSnackbar.js");
        module.SetupVoid("observe", _ => true).SetVoidResult();
        module.SetupVoid("disconnect", _ => true).SetVoidResult();
    }

    [Fact]
    public void ShowMessageAndAccessibleActionButtons()
    {
        // Arrange
        const string message = "Draft outline deleted.";
        const string actionText = "Undo";

        // Act
        var cut = Render<ActionSnackbar>(parameters => parameters
            .Add(component => component.Message, message)
            .Add(component => component.ActionText, actionText));

        // Assert
        cut.Find("[role='status']").TextContent.Trim().ShouldBe(message);
        cut.Find("button[type='button'][data-testid='snackbar-action']")
            .TextContent.Trim().ShouldBe(actionText);
        cut.Find("button[type='button'][data-testid='snackbar-dismiss']")
            .GetAttribute("aria-label").ShouldBe("Melding sluiten");
    }

    [Fact]
    public async Task ShowExpandActionOnlyWhenMessageOverflows()
    {
        // Arrange
        var cut = RenderMessage("Draft outline deleted.");
        cut.FindAll(ExpandButton).ShouldBeEmpty();

        // Act: simulate the available width shrinking and growing again.
        await cut.InvokeAsync(() => cut.Instance.SetOverflow(true));
        cut.Find(ExpandButton).TextContent.Trim().ShouldBe("Meer tonen");
        await cut.InvokeAsync(() => cut.Instance.SetOverflow(false));

        // Assert
        cut.FindAll(ExpandButton).ShouldBeEmpty();
    }

    [Fact]
    public async Task ExpandAndCollapseLongMessage()
    {
        // Arrange
        var message = new string('A', 250);
        var cut = RenderMessage(message);
        await cut.InvokeAsync(() => cut.Instance.SetOverflow(true));
        cut.Find(ExpandButton).GetAttribute("aria-expanded").ShouldBe("false");
        cut.Find(ExpandButton).GetAttribute("aria-controls").ShouldBe(cut.Find("[role='status']").Id);

        // Act
        cut.Find(ExpandButton).Click();

        // Assert
        cut.Find(ExpandButton).GetAttribute("aria-expanded").ShouldBe("true");
        cut.Find(ExpandButton).TextContent.Trim().ShouldBe("Minder tonen");
        cut.Find("[role='status']").TextContent.Trim().ShouldBe(message);
        cut.Find(ExpandButton).Click();
        cut.Find(ExpandButton).GetAttribute("aria-expanded").ShouldBe("false");
    }

    [Fact]
    public async Task ResetExpandedStateWhenMessageChanges()
    {
        // Arrange
        var cut = RenderMessage(new string('A', 250));
        await cut.InvokeAsync(() => cut.Instance.SetOverflow(true));
        cut.Find(ExpandButton).Click();

        // Act
        cut.Render(parameters => parameters.Add(c => c.Message, new string('B', 250)));
        await cut.InvokeAsync(() => cut.Instance.SetOverflow(true));

        // Assert
        cut.Find(ExpandButton).GetAttribute("aria-expanded").ShouldBe("false");
    }

    [Fact]
    public void InvokeActionWithoutDismissingSnackbar()
    {
        // Arrange
        var actionCount = 0;
        var dismissCount = 0;
        var cut = Render<ActionSnackbar>(parameters => parameters
            .Add(component => component.Message, "Draft outline deleted.")
            .Add(component => component.ActionText, "Undo")
            .Add(component => component.OnAction, () => actionCount++)
            .Add(component => component.OnDismiss, () => dismissCount++));

        // Act
        cut.Find("[data-testid='snackbar-action']").Click();

        // Assert
        actionCount.ShouldBe(1);
        dismissCount.ShouldBe(0);
        cut.Find("[role='status']").TextContent.Trim().ShouldBe("Draft outline deleted.");
    }

    [Fact]
    public void InvokeDismissWithoutInvokingAction()
    {
        // Arrange
        var actionCount = 0;
        var dismissCount = 0;
        var cut = Render<ActionSnackbar>(parameters => parameters
            .Add(component => component.Message, "Draft outline deleted.")
            .Add(component => component.ActionText, "Undo")
            .Add(component => component.OnAction, () => actionCount++)
            .Add(component => component.OnDismiss, () => dismissCount++));

        // Act
        cut.Find("[data-testid='snackbar-dismiss']").Click();

        // Assert
        dismissCount.ShouldBe(1);
        actionCount.ShouldBe(0);
    }

    [Fact]
    public void DisableActionWhenRequested()
    {
        // Arrange
        var cut = Render<ActionSnackbar>(parameters => parameters
            .Add(component => component.Message, "Draft outline deleted.")
            .Add(component => component.ActionText, "Undo"));
        cut.Find("[data-testid='snackbar-action']").HasAttribute("disabled").ShouldBeFalse();

        // Act
        cut.Render(parameters => parameters.Add(component => component.ActionDisabled, true));

        // Assert
        cut.Find("[data-testid='snackbar-action']").HasAttribute("disabled").ShouldBeTrue();
        cut.Find("[data-testid='snackbar-dismiss']").HasAttribute("disabled").ShouldBeFalse();

        // Act: a pending action also prevents dismissal.
        cut.Render(parameters => parameters
            .Add(component => component.ActionDisabled, false)
            .Add(component => component.IsBusy, true));

        // Assert
        cut.Find("[data-testid='snackbar-action']").HasAttribute("disabled").ShouldBeTrue();
        cut.Find("[data-testid='snackbar-dismiss']").HasAttribute("disabled").ShouldBeTrue();
    }

    private IRenderedComponent<ActionSnackbar> RenderMessage(string message) =>
        Render<ActionSnackbar>(parameters => parameters
            .Add(c => c.Message, message)
            .Add(c => c.ActionText, "Undo"));
}
