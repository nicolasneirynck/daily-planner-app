using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planning.Domain.Activities;
using Planning.Domain.PlannedActivities;
using Planning.Domain.TimeBlocks;

namespace Planning.Persistence.Configurations.PlannedActivities;

internal class PlannedActivityConfiguration : EntityConfiguration<PlannedActivity>
{
    public override void Configure(EntityTypeBuilder<PlannedActivity> builder)
    {
        base.Configure(builder);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(PlannedActivityRules.MaxNameLength);
        builder.Property(x => x.Description).HasColumnType("text");
        builder.Property(x => x.IsCompleted).HasDefaultValue(false);
        builder.Property(x => x.IsImportant).HasDefaultValue(false);
        builder.Ignore(x => x.StepPlan);
        builder.HasMany(x => x.Steps)
            .WithOne()
            .HasForeignKey(x => x.PlannedActivityId)
            .OnDelete(DeleteBehavior.Cascade); // als PlannedActivity wordt verwijderd verwijdert de database ook de bijbehorende PlannedActivityStep-rijen
        builder.Navigation(x => x.Steps)
            .UsePropertyAccessMode(PropertyAccessMode.Field); // gebruik _steps ipv Steps. Want Steps geeft een alleen-lezen weergave van _steps terug. EF kan bij het laden van een activiteit de stappen aan de lijst toevoegen, terwijl andere code de lijst niet rechtstreeks kan wijzigen. EF omzeilt daarbij StepPlan.AddStep(...)

        builder.HasOne<IdentityUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Activity>()
            .WithMany()
            .HasForeignKey(x => x.ActivityId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<TimeBlock>()
            .WithMany()
            // samengestelde FK -> PlannedActivity (TimeBlockId, UserId) -> TimeBlock (Id, UserId)
            .HasForeignKey(x => new { x.TimeBlockId, x.UserId })
            // HasPrincipal key -> geeft aan over welke kolommen van TimeBlockID het gaat
            .HasPrincipalKey(x => new { x.Id, x.UserId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.UserId, x.Date });
    }
}
