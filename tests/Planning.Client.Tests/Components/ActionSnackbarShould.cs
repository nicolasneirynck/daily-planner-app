using Planning.Client.Components;
using Shouldly;

namespace Planning.Client.Tests.Components;

public class ActionSnackbarShould : BunitContext
{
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
}
