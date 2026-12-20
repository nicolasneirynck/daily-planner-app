using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Planning.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261220120000_AddStepRestoreOperations")]
public partial class AddStepRestoreOperations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StepRestoreOperation",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PlannedActivityId = table.Column<int>(type: "integer", nullable: false),
                OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                RestoredStepId = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StepRestoreOperation", x => x.Id);
                table.ForeignKey(
                    name: "FK_StepRestoreOperation_PlannedActivity_PlannedActivityId",
                    column: x => x.PlannedActivityId,
                    principalTable: "PlannedActivity",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StepRestoreOperation_PlannedActivityId_OperationId",
            table: "StepRestoreOperation",
            columns: new[] { "PlannedActivityId", "OperationId" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "StepRestoreOperation");
    }
}
