using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Planning.Client.DayPlanning;
using Planning.Shared.DayPlanning;
using Planning.Shared.PlannedActivities;
using Serilog;

namespace Planning.Client.Pages;

/// <summary>Coordinates the selected day, its activity cards, and the desktop side panel.</summary>
public partial class DayPlanning
{
    private enum PanelState
    {
        Closed,
        Viewing,
        Creating,
        Editing
    }

    private DateOnly _selectedDate = DateOnly.FromDateTime(DateTime.Today);
    private IReadOnlyList<TimeBlockDto> _timeBlocks = [];
    private bool _isLoading = true;
    private bool _hasLoadError;
    private int _dayLoadVersion;
    private readonly HashSet<int> _completionUpdatesInProgress = [];
    private int? _completionErrorActivityId;
    private PanelState _panelState;
    private int _activityFormVersion;
    private PlannedActivityDetailsDto? _selectedActivityDetails;
    private int? _selectedActivityId;
    private bool _isActivityDetailsLoading;
    private string? _activityDetailsError;
    private bool _isUpdatingDetailsCompletion;
    private bool _detailsCompletionError;
    private bool _showDetailsDeleteConfirmation;
    private bool _isDeletingDetails;
    private string? _detailsDeleteError;
    private int _activityDetailsLoadVersion;
    private int? _initialTimeBlockId;
    private bool _restoreFocusAfterCancel;
    private ElementReference _globalAddButton;
    private ElementReference _activityFormTrigger;
    private ActivityForm? _activeActivityForm;
    private Func<Task>? _pendingPlanningAction;
    
    [Inject] public required IDayPlanningClient DayPlanningService { get; set; }

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    /// <summary>The optional date from the page URL in yyyy-MM-dd format.</summary>
    [SupplyParameterFromQuery(Name = "date")]
    public string? DateQuery { get; set; }

    private string NewActivityUrl =>
        $"/dayplanning/activities/new?date={_selectedDate:yyyy-MM-dd}";

    private bool IsSidePanelOpen => _panelState != PanelState.Closed;
    private bool IsActivityFormOpen => _panelState is PanelState.Creating or PanelState.Editing;

    private string DetailsDeleteConfirmationMessage =>
        $"“{_selectedActivityDetails?.Name}” wordt verwijderd uit je dagplanning.";

    protected override Task OnParametersSetAsync()
    {
        var date = DateOnly.TryParseExact(
            DateQuery, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var parsed)
            ? parsed
            : DateOnly.FromDateTime(DateTime.Today); // als DateQuery ongeldig is of leeg -> vandaag zetten

        return _dayLoadVersion == 0 || date != _selectedDate // _dayLoadVersion == 0 wil zeggen: er is nog nooit geladen
            ? LoadDayAsync(date)
            : Task.CompletedTask; // er hoeft niets opnieuw geladen worden
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_restoreFocusAfterCancel)
            return;

        _restoreFocusAfterCancel = false;

        if (string.IsNullOrEmpty(_activityFormTrigger.Id))
            await _globalAddButton.FocusAsync();
        else
            await _activityFormTrigger.FocusAsync();
    }

    /// <summary>Formats the selected date with a Dutch weekday and month.</summary>
    private static string FormatSelectedDate(DateOnly date)
    {
        var culture = CultureInfo.GetCultureInfo("nl-BE");
        var text = date.ToString("dddd d MMMM", culture);
        return $"{char.ToUpper(text[0], culture)}{text[1..]}"; // char.ToUpper kan van de cultuur afhangen. De letter i wordt bijvoorbeeld I volgens de meeste taalregels, maar İ in het Turks.
    }

    /// <summary>Loads the requested day and ignores responses superseded by a newer day request.</summary>
    private async Task LoadDayAsync(DateOnly date)
    {
        var dayLoadVersion = ++_dayLoadVersion; // verhoogt _dayLoadVersion eerst met 1 en daarna nieuwe waarde opslaan in dayLoadVersion
        ClearActivityDetails();
        _selectedDate = date;
        _isLoading = true;
        _hasLoadError = false;
        _timeBlocks = [];
        _completionErrorActivityId = null;

        try
        {
            var result = await DayPlanningService.GetDayAsync(date);

            if (dayLoadVersion != _dayLoadVersion)
                return;

            if (result.IsSuccess && result.Value is not null)
            {
                _timeBlocks = result.Value.TimeBlocks
                    .OrderBy(block => block.SortOrder)
                    .ToArray();
            }
            else
            {
                _hasLoadError = true;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            if (dayLoadVersion == _dayLoadVersion)
            {
                Log.Warning(ex, "Could not load day planning for {Date}", date);
                _hasLoadError = true;
            }
        }
        finally
        {
            if (dayLoadVersion == _dayLoadVersion)
                _isLoading = false;
        }
    }

    /// <summary>Loads another day and updates the date in the URL.</summary>
    private async Task SelectDateAsync(DateOnly date)
    {
        var requestedDayLoadVersion = _dayLoadVersion + 1;
        await LoadDayAsync(date);
        if (requestedDayLoadVersion != _dayLoadVersion)
            return;

        Navigation.NavigateTo($"/dayplanning?date={date:yyyy-MM-dd}");
    }

    /// <summary>Updates an activity's completion status in the day planning.</summary>
    private async Task ToggleActivityCompletionAsync(PlannedActivityDto activity)
    {
        if (!_completionUpdatesInProgress.Add(activity.Id)) // geeft true terug als ID nieuw is
            return;

        var dayLoadVersion = _dayLoadVersion;
        _completionErrorActivityId = null;
        var newStatus = !activity.IsCompleted;

        try
        {
            var result = await DayPlanningService.SetActivityCompletionAsync(activity.Id, newStatus);

            if (result.IsSuccess)
            {
                activity.IsCompleted = newStatus;
                if (dayLoadVersion == _dayLoadVersion && _selectedActivityDetails?.Id == activity.Id)
                    _selectedActivityDetails.IsCompleted = newStatus;
                return;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException
                                       or JsonException
                                       or InvalidOperationException)
        {
            Log.Warning(ex, "Could not update completion for activity {ActivityId}", activity.Id);
        }
        finally // na return in try en na catch
        {
            _completionUpdatesInProgress.Remove(activity.Id);
        }

        if (dayLoadVersion == _dayLoadVersion)
            _completionErrorActivityId = activity.Id;
    }

    /// <summary>Updates completion in the details panel and synchronizes the day-planning card.</summary>
    private async Task ToggleDetailsCompletionAsync()
    {
        if (_selectedActivityDetails is null || _isUpdatingDetailsCompletion)
            return;

        var details = _selectedActivityDetails;
        var detailsLoadVersion = _activityDetailsLoadVersion;
        var newStatus = !details.IsCompleted;
        _isUpdatingDetailsCompletion = true;
        _detailsCompletionError = false;

        try
        {
            var result = await DayPlanningService.SetActivityCompletionAsync(details.Id, newStatus);
            if (detailsLoadVersion != _activityDetailsLoadVersion)
                return;

            if (result.IsSuccess)
            {
                details.IsCompleted = newStatus;
                var dayActivity = _timeBlocks
                    .SelectMany(block => block.Activities)
                    .FirstOrDefault(activity => activity.Id == details.Id);
                if (dayActivity is not null)
                    dayActivity.IsCompleted = newStatus;
                return;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            Log.Warning(ex, "Could not update completion for activity {ActivityId}", details.Id);
        }
        finally
        {
            if (detailsLoadVersion == _activityDetailsLoadVersion)
                _isUpdatingDetailsCompletion = false;
        }

        if (detailsLoadVersion == _activityDetailsLoadVersion)
            _detailsCompletionError = true;
    }

    /// <summary>Updates the step count shown in the day planning after a details change.</summary>
    private void UpdateDayActivityStepCount((int ActivityId, int StepCount) change)
    {
        if (_selectedActivityDetails?.Id != change.ActivityId)
            return;

        var dayActivity = _timeBlocks
            .SelectMany(block => block.Activities)
            .FirstOrDefault(activity => activity.Id == change.ActivityId);

        if (dayActivity is not null)
            dayActivity.StepCount = change.StepCount;
    }

    /// <summary>
    /// Runs a planning action immediately or defers it until an open form can close.
    /// </summary>
    /// <param name="action">The action to run after any required close confirmation.</param>
    private async Task RequestPlanningActionAsync(Func<Task> action)
    {
        if (!IsActivityFormOpen)
        {
            await action();
            return;
        }

        if (_activeActivityForm is null || _activeActivityForm.IsBusy)
            return;

        _pendingPlanningAction = action;

        await _activeActivityForm.RequestCloseFromPlanningAsync();
    }

    /// <summary>Opens a new activity form after handling any form that is already open.</summary>
    private Task RequestAddActivityAsync(int? timeBlockId, ElementReference trigger) =>
        RequestPlanningActionAsync(() =>
        {
            OpenActivityForm(timeBlockId, trigger);
            return Task.CompletedTask;
        });

    /// <summary>Discards the deferred action when the user chooses to keep editing.</summary>
    private void ClearPendingPlanningAction() => _pendingPlanningAction = null;

    /// <summary>Opens a new-activity form for the chosen time block and remembers its trigger for focus restoration.</summary>
    private void OpenActivityForm(int? timeBlockId, ElementReference trigger)
    {
        ClearActivityDetails();
        _activityFormVersion++;
        _panelState = PanelState.Creating;
        _activityFormTrigger = trigger;
        _initialTimeBlockId = timeBlockId;
        _restoreFocusAfterCancel = false;
    }

    /// <summary>Loads the selected activity while preventing stale responses from replacing a newer selection.</summary>
    private async Task OpenActivityDetailsAsync(int activityId, ElementReference trigger)
    {
        _activityFormTrigger = trigger;
        var detailsLoadVersion = ++_activityDetailsLoadVersion;
        _panelState = PanelState.Viewing;
        _selectedActivityId = activityId;
        _selectedActivityDetails = null;
        _isActivityDetailsLoading = true;
        _activityDetailsError = null;
        _isUpdatingDetailsCompletion = false;
        _detailsCompletionError = false;
        _showDetailsDeleteConfirmation = false;
        _isDeletingDetails = false;
        _detailsDeleteError = null;

        try
        {
            var result = await DayPlanningService.GetActivityAsync(activityId);
            if (detailsLoadVersion != _activityDetailsLoadVersion)
                return;

            if (result.IsSuccess && result.Value is not null)
                _selectedActivityDetails = result.Value;
            else
                _activityDetailsError = "De activiteit kon niet geladen worden.";
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            if (detailsLoadVersion == _activityDetailsLoadVersion)
            {
                Log.Warning(ex, "Could not load activity details for {ActivityId}", activityId);
                _activityDetailsError = "De activiteit kon niet geladen worden.";
            }
        }
        finally
        {
            if (detailsLoadVersion == _activityDetailsLoadVersion)
                _isActivityDetailsLoading = false;
        }
    }

    private void ClearActivityDetails()
    {
        _activityDetailsLoadVersion++;
        _panelState = PanelState.Closed;
        _selectedActivityId = null;
        _selectedActivityDetails = null;
        _activityDetailsError = null;
        _isActivityDetailsLoading = false;
        _isUpdatingDetailsCompletion = false;
        _detailsCompletionError = false;
        _showDetailsDeleteConfirmation = false;
        _isDeletingDetails = false;
        _detailsDeleteError = null;
    }

    /// <summary>Closes the details panel and restores focus to the day planning.</summary>
    private void CloseActivityDetails()
    {
        ClearActivityDetails();
        _restoreFocusAfterCancel = true;
    }

    /// <summary>Requests confirmation before deleting the selected activity.</summary>
    private void ShowDetailsDeleteConfirmation()
    {
        _detailsDeleteError = null;
        _showDetailsDeleteConfirmation = true;
    }

    /// <summary>Dismisses delete confirmation unless deletion is in progress.</summary>
    private void CancelDetailsDeleteConfirmation()
    {
        if (_isDeletingDetails)
            return;

        _showDetailsDeleteConfirmation = false;
        _detailsDeleteError = null;
    }

    /// <summary>Deletes the selected activity and reloads the day planning.</summary>
    private async Task DeleteFromDetailsAsync()
    {
        if (_isDeletingDetails || _selectedActivityDetails is not { } details)
            return;

        var detailsLoadVersion = _activityDetailsLoadVersion;
        _isDeletingDetails = true;
        _detailsDeleteError = null;

        try
        {
            var result = await DayPlanningService.DeletePlannedActivityAsync(details.Id);
            if (detailsLoadVersion != _activityDetailsLoadVersion)
                return;

            if (result.IsSuccess)
            {
                await LoadDayAsync(details.Date);
                _activityFormTrigger = default;
                _restoreFocusAfterCancel = true;
                return;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   or JsonException
                                   or InvalidOperationException)
        {
            Log.Warning(ex, "Could not delete activity {ActivityId}", details.Id);
        }
        finally
        {
            if (detailsLoadVersion == _activityDetailsLoadVersion)
                _isDeletingDetails = false;
        }

        if (detailsLoadVersion == _activityDetailsLoadVersion)
            _detailsDeleteError = "Verwijderen is niet gelukt. Probeer het opnieuw.";
    }

    /// <summary>Shows the selected activity's edit form in the side panel.</summary>
    private void OpenEditPanel()
    {
        if (_selectedActivityDetails is null)
            return;

        _activityFormVersion++;
        _panelState = PanelState.Editing;
        _initialTimeBlockId = _selectedActivityDetails.TimeBlockId;
        _restoreFocusAfterCancel = false;
    }
    
    /// <summary>Clears the form state, including any pending planning action.</summary>
    private void CloseActivityForm()
    {
        _panelState = _selectedActivityId is null
            ? PanelState.Closed
            : PanelState.Viewing;
        _initialTimeBlockId = null;
        _activeActivityForm = null;
        _pendingPlanningAction = null;
    }

    /// <summary>Closes the form and runs any deferred planning action.</summary>
    private async Task CancelActivityForm()
    {
        if (!IsActivityFormOpen)
            return;

        var pendingAction = _pendingPlanningAction;
        CloseActivityForm();
        _restoreFocusAfterCancel = pendingAction is null;
        if (pendingAction is not null)
            await pendingAction();
    }

    /// <summary>Reloads the saved day and reopens an edited activity in the details panel.</summary>
    private async Task ActivitySavedAsync(DateOnly date)
    {
        var editedActivityId = _selectedActivityDetails?.Id;
        CloseActivityForm();
        await LoadDayAsync(date);
        Navigation.NavigateTo($"/dayplanning?date={date:yyyy-MM-dd}", replace: true);

        if (editedActivityId is not null)
            await OpenActivityDetailsAsync(editedActivityId.Value, default);
    }

    /// <summary>Closes the form and reloads the day after an activity is deleted.</summary>
    private async Task ActivityDeletedAsync(DateOnly date)
    {
        CloseActivityForm();
        await LoadDayAsync(date);
    }
}
