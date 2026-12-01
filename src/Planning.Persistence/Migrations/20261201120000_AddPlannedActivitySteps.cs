using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Planning.Persistence;

#nullable disable

namespace Planning.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201120000_AddPlannedActivitySteps")]
public partial class AddPlannedActivitySteps : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PlannedActivityStep",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PlannedActivityId = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlannedActivityStep", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlannedActivityStep_PlannedActivity_PlannedActivityId",
                    column: x => x.PlannedActivityId,
                    principalTable: "PlannedActivity",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlannedActivityStep_PlannedActivityId_SortOrder",
            table: "PlannedActivityStep",
            columns: new[] { "PlannedActivityId", "SortOrder" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "PlannedActivityStep");
    }
}
