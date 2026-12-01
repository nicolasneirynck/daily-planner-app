using FluentValidation;
using Planning.Domain.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public sealed class AddPlannedActivityStepValidator : AbstractValidator<AddPlannedActivityStepRequest>
{
    public AddPlannedActivityStepValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage(StepRules.NameRequiredMessage)
            .MaximumLength(StepRules.MaxNameLength)
            .WithMessage(StepRules.NameTooLongMessage);
    }
}
