using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planning.Domain.PlannedActivities;
using Planning.Persistence.PlannedActivities;

namespace Planning.Persistence.Configurations.PlannedActivities;

internal class StepRestoreOperationConfiguration : EntityConfiguration<StepRestoreOperation>
{
    public override void Configure(EntityTypeBuilder<StepRestoreOperation> builder)
    {
        base.Configure(builder);

        builder.HasIndex(operation => new { operation.PlannedActivityId, operation.OperationId })
            .IsUnique();

        builder.HasOne<PlannedActivity>()
            .WithMany()
            .HasForeignKey(operation => operation.PlannedActivityId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
