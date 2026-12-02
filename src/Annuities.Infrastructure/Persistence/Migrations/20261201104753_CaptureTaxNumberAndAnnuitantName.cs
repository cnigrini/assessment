using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Annuities.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CaptureTaxNumberAndAnnuitantName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TaxNumber",
                table: "Plans",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnnuitantName",
                table: "IncomeSchedules",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TaxNumber",
                table: "Applications",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            // Existing income schedules: the annuitant is the plan's first life.
            migrationBuilder.Sql("""
                UPDATE "IncomeSchedules" s SET "AnnuitantName" = COALESCE(
                    (SELECT l."FullName" FROM "Plans" p JOIN "PlanLives" l ON l."PlanId" = p."Id" AND l."IdNumber" = p."FirstLifeIdNumber"
                     WHERE p."Id" = s."PlanId" LIMIT 1), '');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TaxNumber",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "AnnuitantName",
                table: "IncomeSchedules");

            migrationBuilder.DropColumn(
                name: "TaxNumber",
                table: "Applications");
        }
    }
}
