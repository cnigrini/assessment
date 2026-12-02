using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Annuities.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecordFirstLife : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FirstLifeIdNumber",
                table: "Plans",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "FirstLifeIdNumber",
                table: "Applications",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            // Existing records. An application's lives were saved in the order they were captured, so its first life
            // is the one saved first. A plan takes its first life from its application.
            migrationBuilder.Sql("""
                UPDATE "Applications" a SET "FirstLifeIdNumber" =
                    (SELECT l."IdNumber" FROM "ApplicationLives" l WHERE l."AnnuityApplicationId" = a."Id" ORDER BY l."Id" LIMIT 1);
                UPDATE "Plans" p SET "FirstLifeIdNumber" =
                    (SELECT a."FirstLifeIdNumber" FROM "Applications" a WHERE a."Id" = p."ApplicationId");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FirstLifeIdNumber",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "FirstLifeIdNumber",
                table: "Applications");
        }
    }
}
