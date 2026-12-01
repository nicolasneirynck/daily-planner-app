using Planning.Shared.DayPlanning;

namespace Planning.Services.DayPlanning;

public interface IDayPlanningService
{
    Task<Result<DayPlanningResponse>> GetDayAsync(
        DateOnly date, CancellationToken ctx = default);
}
