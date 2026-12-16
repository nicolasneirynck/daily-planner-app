using FluentValidation;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public sealed class MoveStepValidator : AbstractValidator<MoveStepRequest>
{
    public MoveStepValidator()
    {
        RuleFor(request => request.TargetPosition)
            .GreaterThan(0)
            .WithMessage("Target position must be greater than zero.");
    }
}
