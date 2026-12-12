using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Planning.Shared.PlannedActivities;
using Serilog;

namespace Planning.Client.DayPlanning;

public partial class PlannedActivitySteps
{
    [Inject] private IDayPlanningClient DayPlanningClient { get; set; } = default!;

    [Parameter, EditorRequired]
    public PlannedActivityDetailsDto Activity { get; set; } = default!;

    [Parameter]
    public EventCallback<(int ActivityId, int StepCount)> OnStepCountChanged { get; set; }

    private PlannedActivityDetailsDto? _loadedActivity;
    private List<PlannedActivityStepDto> _steps = [];
    private readonly HashSet<int> _savingStepIds = [];
    private FailedStepCompletion? _failedCompletion;
    private StepNameModel _model = new();
    private EditContext _editContext = default!;
    private FieldIdentifier _nameField;
    private ElementReference _nameInput; // @ref="_nameInput" bewaart een verwijzing naar dit HTML-invoerveld. De component gebruikt die om het veld met _nameInput.FocusAsync() focus te geven
    private ElementReference _addButton;
    private bool _isEditing;
    private bool _isSaving;
    private bool _focusNameAfterRender;
    private bool _focusAddAfterRender;
    private string? _serverNameError;
    private string? _saveError;

    protected override void OnInitialized() => ResetForm();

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
        _savingStepIds.Clear();
        _failedCompletion = null;
        _isEditing = false;
        _isSaving = false;
        _focusNameAfterRender = false;
        _focusAddAfterRender = false;
        ResetForm();
    }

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

    private void OpenEditor()
    {
        _isEditing = true;
        _focusNameAfterRender = true;
    }

    private void CloseEditor()
    {
        _isEditing = false;
        _focusAddAfterRender = true;
        ResetForm();
    }

    private void ResetForm()
    {
        _model = new StepNameModel();
        _editContext = new EditContext(_model);
        _nameField = FieldIdentifier.Create(() => _model.Name); // wijst het naamveld aan dit nieuwe model toe, zodat veldfouten bij juiste veld terechtkomen
        _serverNameError = null;
        _saveError = null;
    }

    // draait na elke wijziging in het naamveld, nadat @bind de nieuwe tekst in _model.Name heeft gezet
    private void HandleNameInput() 
    {
        _serverNameError = null; // oude server- en opslagfouten wissen
        _saveError = null;
        _editContext.NotifyFieldChanged(_nameField); // melden dat het naamveld veranderd is, veldvalidatie kan opnieuw lopen
    }

    private async Task FocusInvalidNameAsync(EditContext _) =>
        await _nameInput.FocusAsync();

    private Task SetStepCompletionAsync(PlannedActivityStepDto step, ChangeEventArgs args) =>
        SaveStepCompletionAsync(step, args.Value is true);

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

    private async Task SaveStepCompletionAsync(PlannedActivityStepDto step, bool isCompleted)
    {
        var activity = Activity;
        if (!ReferenceEquals(activity, _loadedActivity) ||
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
                step.IsCompleted = isCompleted;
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
            _failedCompletion = new FailedStepCompletion(step.Id, step.Name, isCompleted);
    }

    private async Task SaveStepAsync()
    {
        if (_isSaving)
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

    private sealed class StepNameModel
    {
        [VisibleText(ErrorMessage = "Vul een naam in.")]
        [StringLength(250, ErrorMessage = "Gebruik maximaal 250 tekens.")]
        public string Name { get; set; } = string.Empty;
    }

    private sealed record FailedStepCompletion(int StepId, string StepName, bool IsCompleted);
}
