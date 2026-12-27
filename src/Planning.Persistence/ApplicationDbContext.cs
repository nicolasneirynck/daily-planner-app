using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Planning.Domain.Activities;
using Planning.Domain.PlannedActivities;
using Planning.Domain.TimeBlocks;
using Planning.Persistence.PlannedActivities;

namespace Planning.Persistence;

/// <summary>
/// Provides access to planning entities and ASP.NET Core Identity data through Entity Framework Core.
/// </summary>
/// <param name="opts">The options used to configure this database context.</param>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> opts) : IdentityDbContext<IdentityUser>(opts)
{
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<TimeBlock> TimeBlocks => Set<TimeBlock>();
    public DbSet<PlannedActivity> PlannedActivities => Set<PlannedActivity>();
    public DbSet<PlannedActivityStep> PlannedActivitySteps => Set<PlannedActivityStep>();
    public DbSet<StepRestoreOperation> StepRestoreOperations => Set<StepRestoreOperation>();
  
    /// <summary>
    /// Sets default string length and decimal precision for properties without a more specific configuration.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().HaveMaxLength(4_000);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    /// <summary>
    /// Applies Identity mappings and the entity configurations defined in the persistence assembly.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
