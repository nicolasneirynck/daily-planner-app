using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planning.Persistence.Migrations
{
    public partial class RemovePlanningSoftDeletes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "PlannedActivity" AS planned
                WHERE planned."IsDeleted"
                   OR EXISTS (
                       SELECT 1
                       FROM "TimeBlock" AS block
                       WHERE block."Id" = planned."TimeBlockId"
                         AND block."UserId" = planned."UserId"
                         AND block."IsDeleted"
                   );

                DELETE FROM "TimeBlock" WHERE "IsDeleted";
                DELETE FROM "Activity" WHERE "IsDeleted";
                """);

            migrationBuilder.DropColumn(name: "IsDeleted", table: "PlannedActivity");
            migrationBuilder.DropColumn(name: "IsDeleted", table: "TimeBlock");
            migrationBuilder.DropColumn(name: "IsDeleted", table: "Activity");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Activity",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "TimeBlock",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "PlannedActivity",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
