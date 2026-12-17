using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Planning.Persistence;

#nullable disable

namespace Planning.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261216120000_DeferPlannedActivityStepOrderUniqueness")]
public partial class DeferPlannedActivityStepOrderUniqueness : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "PlannedActivityStep"
            ADD CONSTRAINT "IX_PlannedActivityStep_PlannedActivityId_SortOrder"
            UNIQUE USING INDEX "IX_PlannedActivityStep_PlannedActivityId_SortOrder"
            DEFERRABLE INITIALLY DEFERRED;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "PlannedActivityStep"
            DROP CONSTRAINT "IX_PlannedActivityStep_PlannedActivityId_SortOrder";
            """);

        migrationBuilder.CreateIndex(
            name: "IX_PlannedActivityStep_PlannedActivityId_SortOrder",
            table: "PlannedActivityStep",
            columns: new[] { "PlannedActivityId", "SortOrder" },
            unique: true);
    }
}
