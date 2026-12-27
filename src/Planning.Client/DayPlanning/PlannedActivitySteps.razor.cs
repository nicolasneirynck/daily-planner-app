using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Json;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Planning.Client.Http;
using Planning.Shared.PlannedActivities;

namespace Planning.Client.DayPlanning;

/// <summary>
/// Displays an activity's steps and saves additions, completion changes, reordering, deletions and restorations.
/// </summary>
public partial class PlannedActivitySteps
{
    [Inject] private IDayPlanningClient DayPlanningClient { get; set; } = default!;

    /// <summary>
    /// The open activity. A new instance resets the local steps and save state.
    /// </summary>
    [Parameter, EditorRequired]
    public PlannedActivityDetailsDto Activity { get; set; } = default!;

    /// <summary>
    /// Notifies the parent when the saved step count changes.
    /// </summary>
    [Parameter]
    public EventCallback<(int ActivityId, int StepCount)> OnStepCountChanged { get; set; }

    private PlannedActivityDetailsDto? _loadedActivity;
    private List<PlannedActivityStepDto> _steps = [];
    private readonly HashSet<int> _savingStepIds = [];
    private readonly string _popoverIdPrefix = $"step-options-{Guid.NewGuid():N}";
    private readonly BitSortableClassStyles _sortableClasses = new()
    {
        Item = "step-plan-list-item",
        Chosen = "step-plan-chosen",
        Ghost = "step-plan-ghost",
        Drag = "step-plan-drag"
    };
    private readonly BitSortableStrings _sortableStrings = new()
    {
        Instructions = "Druk op spatie of Enter om een stap op te pakken. Verplaats met de pijltjestoetsen, Home of End. Druk op spatie of Enter om neer te zetten, of op Escape om te annuleren.",
        RoleDescription = "verplaatsbare stap",
        PickedUp = item => $"{item.Item} opgepakt, positie {item.Position} van {item.Count}.",
        Moved = item => $"{item.Item} verplaatst naar positie {item.Position} van {item.Count}.",
        Dropped = item => $"{item.Item} neergezet op positie {item.Position} van {item.Count}.",
        Canceled = item => $"Verplaatsen van {item.Item} geannuleerd.",
        Refused = item => $"{item.Item} kan niet naar deze positie worden verplaatst.",
        Locked = item => $"{item.Item} kan nu niet worden verplaatst."
    };
    private FailedStepCompletion? _failedCompletion;
    private FailedStepDeletion? _failedDeletion;
    private RestoreStepRequest? _undo;
    private RestoreState _restoreState;
    private Dictionary<int, bool>? _completionsDuringReload;

    private StepNameModel _model = new();
    private EditContext _editContext = default!;
    private FieldIdentifier _nameField;
    private ElementReference _nameInput; // @ref="_nameInput" bewaart een verwijzing naar dit HTML-invoerveld. De component gebruikt die om het veld met _nameInput.FocusAsync() focus te geven
    private ElementReference _addButton;
    private bool _isEditing;
    private bool _isSaving;
    private bool _isReordering;
    private int? _deletingStepId;
    private bool _focusNameAfterRender;
    private bool _focusAddAfterRender;
    private string? _serverNameError;
    private string? _saveError;
    private string? _reorderError;

    private enum RestoreState { Ready, Restoring, Rejected, Unconfirmed, Reloading, ReloadFailed }

    private bool StructureChangePending => _isSaving || _isReordering || _deletingStepId is not null;

    // An unconfirmed restore can be retried, but the list may be out of date.
    private bool StructureBlocked =>
        StructureChangePending ||
        _restoreState == RestoreState.Restoring ||
        _restoreState == RestoreState.Unconfirmed ||
        _restoreState == RestoreState.Reloading ||
        _restoreState == RestoreState.ReloadFailed;

    private string UndoMessage => _restoreState switch
    {
        RestoreState.Restoring => $"De stap wordt hersteld. Je kunt ondertussen stappen afvinken. Stap ‘{_undo?.Name}’.",
        RestoreState.Unconfirmed => $"Herstel is onzeker voor ‘{_undo?.Name}’.",
        _ => $"Verwijderde stap ‘{_undo?.Name}’."
    };

    /// <summary>
    /// Creates the edit context used for step-name validation.
    /// </summary>
    protected override void OnInitialized() => ResetForm();

    /// <summary>
    /// Replaces local state only when a different activity instance is supplied.
    /// Parent rerenders with the same instance retain in-progress edits and saves.
    /// </summary>
    protected override void OnParametersSet()
    {
        /*
         * OnParametersSet() draait telkens wanneer Blazor parameters aan de component doorgeeft.
         * Dat kan ook gebeuren als de bovenliggende component opnieuw rendert, terwijl het nog om dezelfde activiteit gaat.
         *
         * Bv je opent een activiteit, klikt op ‘Stap toevoegen’ en typt een naam.
         * Vervolgens verandert de bovenliggende activiteitweergave van toestand, bijvoorbeeld doordat de voltooiingsstatus wordt bijgewerkt.
         * Blazor rendert die weergave opnieuw en geeft hetzelfde Activity-object opnieuw door aan PlannedActivitySteps.
         */
        if (ReferenceEquals(_loadedActivity, Activity))
            return;

        _loadedActivity = Activity;
        _steps = Activity.Steps.OrderBy(step => step.SortOrder).ToList();
        _undo = null;
        _restoreState = RestoreState.Ready;
        _completionsDuringReload = null;
        _savingStepIds.Clear();
        _failedCompletion = null;
        _failedDeletion = null;
        _reorderError = null;
        _isEditing = false;
        _isSaving = false;
        _isReordering = false;
        _deletingStepId = null;
        _focusNameAfterRender = false;
        _focusAddAfterRender = false;
        ResetForm();
    }

    /// <summary>
    /// Moves keyboard focus to the step-name field or add button after a UI transition.
    /// </summary>
    /// <param name="firstRender">Provided by Blazor; focus is controlled by the pending focus flags.</param>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusNameAfterRender)
        {
            _focusNameAfterRender = false;
            await _nameInput.FocusAsync();
        }

        if (_focusAddAfterRender)
        {
            _focusAddAfterRender = false;
            await _addButton.FocusAsync();
        }
    }

    private string StepPopoverId(int stepId) => $"{_popoverIdPrefix}-{stepId}";

    /// <summary>
    /// Opens the step editor and requests focus on its name field after rendering.
    /// </summary>
    private void OpenEditor()
    {
        if (StructureBlocked)
            return;

        _isEditing = true;
        _focusNameAfterRender = true;
    }

    /// <summary>
    /// Closes and clears the editor, then restores focus to the add button.
    /// </summary>
    private void CloseEditor()
    {
        _isEditing = false;
        _focusAddAfterRender = true;
        ResetForm();
    }

    /// <summary>
    /// Recreates validation state and clears errors for the step-name form.
    /// </summary>
    private void ResetForm()
    {
        _model = new StepNameModel();
        _editContext = new EditContext(_model);
        _nameField = FieldIdentifier.Create(() => _model.Name); // wijst het naamveld aan dit nieuwe model toe, zodat veldfouten bij juiste veld terechtkomen
        _serverNameError = null;
        _saveError = null;
    }

    // draait na elke wijziging in het naamveld, nadat @bind de nieuwe tekst in _model.Name heeft gezet
    /// <summary>
    /// Clears stale errors and notifies the edit context after the step name changes.
    /// </summary>
    private void HandleNameInput() 
    {
        _serverNameError = null; // oude server- en opslagfouten wissen
        _saveError = null;
        _editContext.NotifyFieldChanged(_nameField); // melden dat het naamveld veranderd is, veldvalidatie kan opnieuw lopen
    }

    /// <summary>
    /// Returns focus to the name field when form validation fails.
    /// </summary>
    /// <param name="_">The edit context supplied by the form event.</param>
    private async Task FocusInvalidNameAsync(EditContext _) =>
        await _nameInput.FocusAsync();

    /// <summary>
    /// Retries the failed completion change without changing the displayed saved state first.
    /// </summary>
    private Task RetryStepCompletionAsync()
    {
        var failedCompletion = _failedCompletion;
        if (failedCompletion is null)
            return Task.CompletedTask;

        var step = _steps.SingleOrDefault(item => item.Id == failedCompletion.StepId);

        return step is null
            ? Task.CompletedTask
            : SaveStepCompletionAsync(step, failedCompletion.IsCompleted);
    }

    /// <summary>
    /// Retries deletion of the step retained after a failed request.
    /// </summary>
    private Task RetryStepDeletionAsync()
    {
        var failedDeletion = _failedDeletion;
        if (failedDeletion is null)
            return Task.CompletedTask;

        var step = _steps.SingleOrDefault(item => item.Id == failedDeletion.StepId);

        return step is null
            ? Task.CompletedTask
            : DeleteStepAsync(step);
    }

    /// <summary>
    /// Confirms a visible move only after the server saves its one-based position.
    /// BitSortable restores the prior order when this callback returns false.
    /// </summary>
    private async Task<bool> ConfirmStepMoveAsync(BitSortableEventArgs<PlannedActivityStepDto> move)
    {
        var activity = Activity;
        if (!ReferenceEquals(activity, _loadedActivity) ||
            StructureBlocked || !_steps.Contains(move.Item))
            return false;

        _isReordering = true;
        _reorderError = null;
        StateHasChanged(); // zo kan de gebruiker tijdens het wachten op de API zien dat de stap wordt opgeslagen (rij krijgt aria-busy="true"), de checkbox en optiesknop worden uitgeschakeld, en een oude foutmelding verdwijnt.

        var saved = false;
        try
        {
            var result = await DayPlanningClient.MoveStepAsync(
                activity.Id, move.Item.Id, move.NewIndex + 1);
            saved = result.IsSuccess;
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            Log.Warning(ex,
                "Could not move step {StepId} in activity {ActivityId}",
                move.Item.Id, activity.Id);
        }
        finally
        {
            if (ReferenceEquals(activity, _loadedActivity))
            {
                // zorgen dat de SortOrder-waarde van elk object overeenkomt met zijn nieuwe plek in de lijst. BitSortable heeft eerder al de volgorden van de objecten in _steps aangepast bij het verslepen
                // enkel bij saved == true -> Mislukt de opslag, dan geeft ConfirmStepMoveAsync false terug en zet BitSortable de lijst terug
                if (saved)
                    UpdateSortOrders();
                else
                    _reorderError = "Volgorde opslaan is niet gelukt. De vorige volgorde is hersteld.";

                _isReordering = false;
                StateHasChanged();
            }
        }

        return saved;
    }

    /// <summary>
    /// Saves one completion change and updates the displayed state only after success.
    /// Ignores a late response if a different activity has been opened.
    /// </summary>
    /// <param name="step">The step the user checks or unchecks.</param>
    /// <param name="isCompleted">The requested state, which may differ from the last saved state.</param>
    private async Task SaveStepCompletionAsync(PlannedActivityStepDto step, bool isCompleted)
    {
        var activity = Activity;
        if (!ReferenceEquals(activity, _loadedActivity) ||
            _deletingStepId == step.Id ||
            !_savingStepIds.Add(step.Id))
            return;

        _failedCompletion = null;
        StateHasChanged();

        try
        {
            var result = await DayPlanningClient.SetStepCompletionAsync(activity.Id, step.Id, isCompleted);

            if (!ReferenceEquals(activity, _loadedActivity))
                return;

            if (result.IsSuccess)
            {
                // A reload may have replaced the row while the completion request was pending.
                var current = _steps.SingleOrDefault(item => item.Id == step.Id);
                if (current is not null)
                    current.IsCompleted = isCompleted;

                if (_completionsDuringReload is not null)
                    _completionsDuringReload[step.Id] = isCompleted;
                return;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            Log.Warning(ex,
                "Could not update completion for step {StepId} in activity {ActivityId}",
                step.Id, activity.Id);
        }
        finally
        {
            if (ReferenceEquals(activity, _loadedActivity))
                _savingStepIds.Remove(step.Id);
        }

        if (ReferenceEquals(activity, _loadedActivity))
        {
            _failedDeletion = null;
            _failedCompletion = new FailedStepCompletion(step.Id, step.Name, isCompleted);
        }
    }

    /// <summary>
    /// Removes a step from the displayed plan only after the API confirms deletion.
    /// Ignores a late response if another activity has been opened.
    /// </summary>
    private async Task DeleteStepAsync(PlannedActivityStepDto step)
    {
        var activity = Activity;
        if (!ReferenceEquals(activity, _loadedActivity) ||
            StructureBlocked ||
            _savingStepIds.Contains(step.Id) ||
            !_steps.Contains(step))
            return;

        _deletingStepId = step.Id;
        _failedDeletion = null;

        var deleted = false;
        try
        {
            var result = await DayPlanningClient.DeleteStepAsync(activity.Id, step.Id);
            deleted = result.IsSuccess;
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            Log.Warning(ex,
                "Could not delete step {StepId} from activity {ActivityId}",
                step.Id, activity.Id);
        }
        finally
        {
            if (ReferenceEquals(activity, _loadedActivity))
                _deletingStepId = null;
        }

        if (!ReferenceEquals(activity, _loadedActivity))
            return;

        if (deleted)
        {
            _restoreState = RestoreState.Ready;
            // Stored sort orders can have gaps after previous deletions.
            _undo = new RestoreStepRequest
            {
                OperationId = Guid.NewGuid(),
                Name = step.Name,
                IsCompleted = step.IsCompleted,
                TargetPosition = _steps.IndexOf(step) + 1
            };
            
            _steps.Remove(step);

            if (_failedCompletion?.StepId == step.Id)
                _failedCompletion = null;

            FocusStepEditorOrAddButton();

            await OnStepCountChanged.InvokeAsync((activity.Id, _steps.Count));
            return;
        }

        _failedCompletion = null;
        _failedDeletion = new FailedStepDeletion(step.Id, step.Name);
    }

    private void UpdateSortOrders()
    {
        for (var index = 0; index < _steps.Count; index++)
            _steps[index].SortOrder = index + 1;
    }

    private void FocusStepEditorOrAddButton()
    {
        if (_isEditing)
            _focusNameAfterRender = true;
        else
            _focusAddAfterRender = true;
    }

    private async Task DismissUndoAsync()
    {
        if (_undo is null || _restoreState == RestoreState.Restoring)
            return;

        _undo = null;
        
        if (_restoreState == RestoreState.Unconfirmed)
        {
            await ReloadStepsAsync();
            return;
        }

        _restoreState = RestoreState.Ready;
        
        if (!StructureChangePending)
            FocusStepEditorOrAddButton();
    }

    private async Task RestoreStepAsync()
    {
        var request = _undo;
        if (request is null || StructureChangePending || _restoreState == RestoreState.Restoring)
            return;

        // A previous attempt may already have succeeded despite a lost response.
        var wasUnconfirmed = _restoreState == RestoreState.Unconfirmed;
        
        _restoreState = RestoreState.Restoring;
        ClientResult<PlannedActivityStepDto> result;
        
        try
        {
            result = await DayPlanningClient.RestoreStepAsync(Activity.Id, request);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                   or InvalidOperationException or OperationCanceledException)
        {
            if (request == _undo)
            {
                Log.Warning(ex, "Could not confirm step restoration in activity {ActivityId}", Activity.Id);
                _restoreState = RestoreState.Unconfirmed;
            }
            return;
        }

        if (request != _undo)
            return;

        if (result.StatusCode == HttpStatusCode.OK)
        {
            // The returned step may have moved since the original request.
            _undo = null;
            await ReloadStepsAsync();
            return;
        }

        if (result.StatusCode == HttpStatusCode.Created && result.Value is not null)
        {
            _steps.Insert(request.TargetPosition - 1, result.Value);
            UpdateSortOrders();
            _undo = null;
            _restoreState = RestoreState.Ready;
            FocusStepEditorOrAddButton();
            await OnStepCountChanged.InvokeAsync((Activity.Id, _steps.Count));
            return;
        }

        // A rejected retry cannot rule out a previously committed request.
        _restoreState = !wasUnconfirmed && result.StatusCode is >= HttpStatusCode.BadRequest
            and < HttpStatusCode.InternalServerError and not HttpStatusCode.RequestTimeout
            ? RestoreState.Rejected
            : RestoreState.Unconfirmed;
    }

    private async Task ReloadStepsAsync()
    {
        if (_restoreState == RestoreState.Reloading)
            return;

        var activity = Activity;
        _restoreState = RestoreState.Reloading;
        _completionsDuringReload = [];
        StateHasChanged();

        try
        {
            var result = await DayPlanningClient.GetActivityAsync(activity.Id);
            if (!ReferenceEquals(activity, _loadedActivity))
                return;

            if (!result.IsSuccess || result.Value?.Id != activity.Id)
            {
                _restoreState = RestoreState.ReloadFailed;
                return;
            }

            _steps = result.Value.Steps.OrderBy(step => step.SortOrder).ToList();
            // Preserve saves confirmed after the server may have read the list.
            foreach (var step in _steps)
            {
                if (_completionsDuringReload.TryGetValue(step.Id, out var completed))
                    step.IsCompleted = completed;
            }

            _restoreState = RestoreState.Ready;
            FocusStepEditorOrAddButton();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                   or InvalidOperationException or OperationCanceledException)
        {
            if (ReferenceEquals(activity, _loadedActivity))
            {
                Log.Warning(ex, "Could not reload steps for activity {ActivityId}", activity.Id);
                _restoreState = RestoreState.ReloadFailed;
            }
            return;
        }
        finally
        {
            if (ReferenceEquals(activity, _loadedActivity))
                _completionsDuringReload = null;
        }

        await OnStepCountChanged.InvokeAsync((activity.Id, _steps.Count));
    }

    /// <summary>
    /// Adds a step and ignores a late API response if another activity has been opened.
    /// </summary>
    private async Task SaveStepAsync()
    {
        if (StructureBlocked)
            return;

        _isSaving = true;
        _serverNameError = null;
        _saveError = null;

        var activity = Activity;

        try
        {
            var result = await DayPlanningClient.AddStepAsync(activity.Id,
                new AddPlannedActivityStepRequest { Name = _model.Name.Trim() });

            // beschermen voor laat API-antwoord:
            if (!ReferenceEquals(activity, _loadedActivity))
                return;

            if (result.IsSuccess && result.Value is not null)
            {
                _steps.Add(result.Value);
                _steps.Sort((left, right) => left.SortOrder.CompareTo(right.SortOrder));
                CloseEditor();
                await OnStepCountChanged.InvokeAsync((activity.Id, _steps.Count));
                return;
            }

            if (result.FieldErrors.Any(error =>
                    error.Name.Equals("name", StringComparison.OrdinalIgnoreCase)))
            {
                _serverNameError = "Controleer de naam van deze stap en probeer opnieuw.";
                _focusNameAfterRender = true;
            }
            else
                _saveError = "Opslaan is niet gelukt. Probeer het opnieuw.";
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            Log.Warning(ex, "Could not add a step to activity {ActivityId}", activity.Id);
            if (ReferenceEquals(activity, _loadedActivity))
                _saveError = "Opslaan is niet gelukt. Probeer het opnieuw.";
        }
        finally
        {
            if (ReferenceEquals(activity, _loadedActivity))
                _isSaving = false; // als al nieuwe activiteit is geladen heeft onParameterSet ze op false gezet
        }
    }

    /// <summary>
    /// Holds the step name and its validation rules while the add-step editor is open.
    /// </summary>
    private sealed class StepNameModel
    {
        [VisibleText(ErrorMessage = "Vul een naam in.")]
        [StringLength(250, ErrorMessage = "Gebruik maximaal 250 tekens.")]
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// Retains the requested state for retry while the step keeps its last saved state.
    /// </summary>
    /// <param name="StepId">Identifies the step to retry.</param>
    /// <param name="StepName">Names the step in the retry button's accessible label.</param>
    /// <param name="IsCompleted">The completion state requested by the user.</param>
    private sealed record FailedStepCompletion(int StepId, string StepName, bool IsCompleted);

    /// <summary>
    /// Identifies the step retained after a failed deletion for the retry action.
    /// </summary>
    private sealed record FailedStepDeletion(int StepId, string StepName);
}
