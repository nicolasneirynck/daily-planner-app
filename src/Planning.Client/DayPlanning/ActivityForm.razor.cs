using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Planning.Client.Http;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;
using Serilog;

namespace Planning.Client.DayPlanning;

/// <summary>Creates or edits a planned activity on a page or in a side panel.</summary>
public partial class ActivityForm : IDisposable
{
    [Inject]
    private IDayPlanningClient DayPlanningClient { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    /// <summary>The date initially selected when the form opens.</summary>
    [Parameter, EditorRequired]
    public DateOnly InitialDate { get; set; }

    /// <summary>The time block initially selected when the form opens.</summary>
    [Parameter]
    public int? InitialTimeBlockId { get; set; }

    /// <summary>Determines whether the form appears on a page or in the side panel.</summary>
    [Parameter]
    public ActivityFormPresentation Presentation { get; set; } =
        ActivityFormPresentation.Page;

    /// <summary>The activity to edit, or null when creating a new activity.</summary>
    [Parameter]
    public PlannedActivityDetailsDto? ExistingActivity { get; set; }

    /// <summary>The time blocks available for the selected date.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TimeBlockDto> TimeBlocks { get; set; } = [];

    [Parameter, EditorRequired]
    public EventCallback OnClose { get; set; }

    /// <summary>
    /// Called when the user chooses to keep editing after a close warning.
    /// </summary>
    [Parameter]
    public EventCallback OnContinueEditing { get; set; }

    /// <summary>Reports the date of the saved activity so the parent can reload that day.</summary>
    [Parameter, EditorRequired]
    public EventCallback<DateOnly> OnSaved { get; set; }

    /// <summary>Reports the date of a deleted activity so the parent can reload that day.</summary>
    [Parameter, EditorRequired]
    public EventCallback<DateOnly> OnDeleted { get; set; }

    private ElementReference _pageTitle;
    private ElementReference _closeButton;
    private readonly ActivityFormModel _model = new();
    private EditContext _editContext = default!; // EditContext: houdt onder meer het formuliermodel, gewijzigde velden en validatiefouten bij.
                                                 // = default!: zegt tegen de C#-compiler: “Dit veld krijgt later een waarde.” De ! onderdrukt de waarschuwing dat het nu nog null is.
    private FieldIdentifier _nameField;
    private FieldIdentifier _descriptionField;
    private FieldIdentifier _timeBlockField;
    private ValidationMessageStore _serverMessages = default!; // een opslag voor validatiemeldingen van de server. Die is gekoppeld aan _editContext, zodat het formulier ze samen met Blazors gewone veldmeldingen kan tonen.
    private string? _saveError;
    private string? _deleteError;
    private bool _isDeleting;
    private bool _isAwaitingDeleteConfirmation;
    private ElementReference _deleteButton;
    private bool _focusDeleteButtonAfterRender;
    private bool _focusCloseButtonAfterRender;
    private bool _isSaving;
    private bool _isAwaitingCloseConfirmation;
    private bool _allowNavigation;
    private string? _pendingLocation;

    /// <summary>Whether a save or delete operation is in progress.</summary>
    public bool IsBusy => _isSaving || _isDeleting;

    private bool ShowCloseIcon =>
        Presentation == ActivityFormPresentation.Panel && ExistingActivity is null;

    private bool HasChangesToSave =>
        ExistingActivity is not null &&
        (_model.Name.Trim() != ExistingActivity.Name.Trim() ||
         NormalizeDescription(_model.Description) !=
             NormalizeDescription(ExistingActivity.Description) ||
         _model.Date != InitialDate ||
         _model.TimeBlockId != InitialTimeBlockId ||
         _model.IsImportant != ExistingActivity.IsImportant);

    private bool HasChangedFormValues =>
        _model.Name != (ExistingActivity?.Name ?? string.Empty) ||
        (_model.Description ?? string.Empty) !=
            (ExistingActivity?.Description ?? string.Empty) ||
        _model.Date != InitialDate ||
        _model.TimeBlockId != InitialTimeBlockId ||
        _model.IsImportant != (ExistingActivity?.IsImportant ?? false);

    private static string? NormalizeDescription(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    protected override void OnInitialized()
    {
        _model.Name = ExistingActivity?.Name ?? string.Empty;
        _model.Description = ExistingActivity?.Description;
        _model.Date = InitialDate;
        _model.TimeBlockId = InitialTimeBlockId;
        _model.IsImportant = ExistingActivity?.IsImportant ?? false;
        _editContext = new EditContext(_model);
        _nameField = FieldIdentifier.Create(() => _model.Name); // Een FieldIdentifier bewaart welk model en welke eigenschap bedoeld worden. Daarmee kan de code later bijvoorbeeld de foutmeldingen van precies het naamveld opvragen of aan de EditContext melden dat TimeBlockId gewijzigd is.
        _descriptionField = FieldIdentifier.Create(() => _model.Description);
        _timeBlockField = FieldIdentifier.Create(() => _model.TimeBlockId);
        _serverMessages = new ValidationMessageStore(_editContext); // maakt een opslag voor serverfouten en koppelt die aan het formulier (_editContext)
        _editContext.OnValidationRequested += ClearServerMessagesOnSubmit; // registreert ClearServerMessagesOnSubmit als handler voor een validatieverzoek. Bij het indienen vraagt EditForm om validatie; de handler wist dan eerdere serverfouten uit die opslag.
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
            await _pageTitle.FocusAsync();

        if (_focusDeleteButtonAfterRender)
        {
            _focusDeleteButtonAfterRender = false;
            await _deleteButton.FocusAsync();
        }

        if (_focusCloseButtonAfterRender)
        {
            _focusCloseButtonAfterRender = false;
            await _closeButton.FocusAsync();
        }
    }

    private void ShowDeleteConfirmation() =>
        _isAwaitingDeleteConfirmation = true;

    private void CancelDeleteConfirmation()
    {
        _isAwaitingDeleteConfirmation = false;
        _focusDeleteButtonAfterRender = true;
    }

    private async Task RequestCloseAsync()
    {
        if (IsBusy || _isAwaitingCloseConfirmation)
            return;

        if (!HasChangedFormValues)
        {
            await OnClose.InvokeAsync();
            return;
        }

        _isAwaitingCloseConfirmation = true;
    }

    /// <summary>
    /// Requests closure from the day planning. Closes immediately when there are no
    /// unsaved changes and asks for confirmation otherwise.
    /// </summary>
    public async Task RequestCloseFromPlanningAsync()
    {
        await RequestCloseAsync();
        if (_isAwaitingCloseConfirmation)
            await InvokeAsync(StateHasChanged);
    }

    private async Task ContinueEditing()
    {
        _isAwaitingCloseConfirmation = false;
        _pendingLocation = null;
        _focusCloseButtonAfterRender = true;
        await OnContinueEditing.InvokeAsync();
    }

    private async Task DiscardChangesAsync()
    {
        _allowNavigation = true;
        try
        {
            if (_pendingLocation is not null)
                Navigation.NavigateTo(_pendingLocation);
            else
                await OnClose.InvokeAsync();
        }
        catch
        {
            _allowNavigation = false;
            throw;
        }
    }

    private async Task BeforeNavigationAsync(LocationChangingContext context)
    {
        if (_allowNavigation || !HasChangedFormValues)
            return;

        context.PreventNavigation();
        _pendingLocation = context.TargetLocation; // context.TargetLocation is de URL waar de gebruiker naartoe probeert te gaan
        await RequestCloseAsync();
        await InvokeAsync(StateHasChanged);
    }

    private string DeleteConfirmationMessage =>
        $"“{ExistingActivity!.Name}” wordt verwijderd uit je dagplanning.";

    private async Task SubmitAsync()
    {
        if (_isSaving || (ExistingActivity is not null && !HasChangesToSave))
            return;

        var timeBlockId = _model.TimeBlockId
            ?? throw new InvalidOperationException("A time block is required.");
        var name = _model.Name.Trim();
        var description = _model.Description?.Trim();
        _isSaving = true;
        _saveError = null;

        try
        {
            ClientResult result;

            if (ExistingActivity is not null)
            {
                result = await DayPlanningClient.UpdateActivityAsync(
                    ExistingActivity.Id, new UpdatePlannedActivityRequest
                    {
                        Date = _model.Date,
                        TimeBlockId = timeBlockId,
                        Name = name,
                        Description = NormalizeDescription(description),
                        IsImportant = _model.IsImportant
                    });
            }
            else
            {
                result = await DayPlanningClient.CreateActivityAsync(
                    new CreatePlannedActivityRequest
                    {
                        Date = _model.Date,
                        TimeBlockId = timeBlockId,
                        Name = name,
                        Description = description,
                        IsImportant = _model.IsImportant
                    });
            }

            if (result.IsSuccess)
            {
                _allowNavigation = true;
                await OnSaved.InvokeAsync(_model.Date); // het formulier meldt aan bovenliggend compontent dat het een succes is + geeft datum mee die nu in het formulier staat zodat bovenliggend component kan terugnavigeren naar de dagplanning van die datum en dag opnieuw kan laden (indien nodig)
                return;
            }

            ApplySaveErrors(result);
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            _allowNavigation = false;
            Log.Warning(ex, "Could not save activity for {Date}", _model.Date);
            _saveError = "Opslaan is niet gelukt. Probeer het opnieuw.";
        }
        finally
        {
            _isSaving = false;
        }
    }

    private void ApplySaveErrors(ClientResult result)
    {
        var fieldErrors = result.FieldErrors
            .Where(error => error.Name is "name" or "description")
            .ToArray();

        _serverMessages.Clear();
        foreach (var error in fieldErrors.Where(error => error.Name == "name"))
            _serverMessages.Add(_nameField, error.Message);
        foreach (var error in fieldErrors.Where(error => error.Name == "description"))
            _serverMessages.Add(_descriptionField, error.Message);
        _editContext.NotifyValidationStateChanged();

        var hasOtherErrors = result.FieldErrors.Any(error =>
            error.Name is not ("name" or "description" or "$"));
        _saveError = fieldErrors.Length > 0 && !hasOtherErrors
            ? null
            : "Opslaan is niet gelukt. Probeer het opnieuw.";
    }

    private async Task DeleteAsync()
    {
        if (_isDeleting || ExistingActivity is null)
            return;

        var activityId = ExistingActivity.Id;
        _isDeleting = true;
        _deleteError = null;

        try
        {
            var result = await DayPlanningClient.DeletePlannedActivityAsync(activityId);
            if (!result.IsSuccess)
            {
                _deleteError = "Verwijderen is niet gelukt. Probeer het opnieuw.";
                return;
            }

            _allowNavigation = true;
            await OnDeleted.InvokeAsync(InitialDate);
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            _allowNavigation = false;
            Log.Warning(ex, "Could not delete activity {ActivityId}", activityId);
            _deleteError = "Verwijderen is niet gelukt. Probeer het opnieuw.";
        }
        finally
        {
            _isDeleting = false;
        }
    }

    /*  Deze methode wordt aangeroepen wanneer het formulier om validatie vraagt, bijvoorbeeld bij indienen.
        _serverMessages.Clear() wist dan de eerdere serverfouten uit de ValidationMessageStore.

        Dat is nodig omdat Blazor een formulier met een nog aanwezige serverfout anders als ongeldig ziet
        en de tweede opslagpoging niet zou starten. De clientvalidatie wordt bij die indiening opnieuw uitgevoerd; de invoerregels blijven dus gelden.
       */
    private void ClearServerMessagesOnSubmit(object? sender, ValidationRequestedEventArgs args) =>
        _serverMessages.Clear();

    private void HandleNameInput(ChangeEventArgs args)
    {
        _model.Name = args.Value?.ToString() ?? string.Empty; // De nieuwe tekst uit args.Value wordt in _model.Name gezet. Als er geen waarde is, wordt dat "".
        _serverMessages.Clear(_nameField);
        _editContext.NotifyFieldChanged(_nameField); // NotifyFieldChanged(_nameField) meldt aan de EditContext dat de naam is gewijzigd. De DataAnnotationsValidator controleert daardoor opnieuw de regels voor dit veld.
    }

    private void HandleDescriptionInput(ChangeEventArgs args)
    {
        _model.Description = args.Value?.ToString();
        _serverMessages.Clear(_descriptionField);
        _editContext.NotifyFieldChanged(_descriptionField);
    }

    private void HandleTimeBlockChange()
    {
        _editContext.NotifyFieldChanged(_timeBlockField);
    }

    public void Dispose()
    {
        _editContext.OnValidationRequested -= ClearServerMessagesOnSubmit;
    }
}
