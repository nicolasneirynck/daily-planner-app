using FluentValidation;
using Planning.Domain.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public sealed class RestoreStepValidator : AbstractValidator<RestoreStepRequest>
{
    public RestoreStepValidator()
    {
        RuleFor(request => request.OperationId)
            .NotEmpty()
            .WithMessage("Operation ID is required.");

        RuleFor(request => request.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage(StepRules.NameRequiredMessage)
            .MaximumLength(StepRules.MaxNameLength)
            .WithMessage(StepRules.NameTooLongMessage);

        RuleFor(request => request.TargetPosition)
            .GreaterThan(0)
            .WithMessage("Target position must be greater than zero.");
    }
}
