using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planning.Domain.PlannedActivities;

namespace Planning.Persistence.Configurations.PlannedActivities;

internal class PlannedActivityStepConfiguration : EntityConfiguration<PlannedActivityStep>
{
    public override void Configure(EntityTypeBuilder<PlannedActivityStep> builder)
    {
        base.Configure(builder);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(StepRules.MaxNameLength);
        builder.Property(x => x.IsCompleted).HasDefaultValue(false);
        // DeferPlannedActivityStepOrderUniqueness converts this index to a deferrable
        // unique constraint. Preserve that behavior in future migrations: MoveStepAsync
        // can temporarily assign duplicate positions within its transaction.
        builder.HasIndex(x => new { x.PlannedActivityId, x.SortOrder }).IsUnique();
    }
}
