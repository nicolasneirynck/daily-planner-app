using Microsoft.AspNetCore.Components;

namespace Planning.Client.DayPlanning;

/// <summary>
/// Displays controls for choosing another day without changing the selected date itself.
/// </summary>
public partial class DateNavigation
{
    /// <summary>
    /// The date currently displayed by the parent component.
    /// </summary>
    [Parameter, EditorRequired]
    public DateOnly SelectedDate { get; set; }

    /// <summary>
    /// Requests a new date from the parent component.
    /// </summary>
    [Parameter, EditorRequired]
    public EventCallback<DateOnly> DateRequested { get; set; }

    private bool IsToday =>
        SelectedDate == DateOnly.FromDateTime(DateTime.Today);
}
