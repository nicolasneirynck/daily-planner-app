using FluentValidation;
using Planning.Domain.PlannedActivities;
using Planning.Shared.PlannedActivities;

namespace Planning.Server.Endpoints.PlannedActivities;

public sealed class UpdatePlannedActivityValidator
    : AbstractValidator<UpdatePlannedActivityRequest>
{
    public UpdatePlannedActivityValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage(PlannedActivityRules.NameRequiredMessage)
            .MaximumLength(PlannedActivityRules.MaxNameLength)
            .WithMessage(PlannedActivityRules.NameTooLongMessage);

        RuleFor(request => request.Description)
            .MaximumLength(PlannedActivityRules.MaxDescriptionLength)
            .WithMessage(PlannedActivityRules.DescriptionTooLongMessage);
    }
}
