using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Planning.Persistence;

#nullable disable

namespace Planning.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261212120000_AddPlannedActivityStepCompletion")]
public partial class AddPlannedActivityStepCompletion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsCompleted",
            table: "PlannedActivityStep",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsCompleted",
            table: "PlannedActivityStep");
    }
}
