using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Annuities.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeathNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "PaymentInstructions",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PaymentsStopAfter",
                table: "IncomeSchedules",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DeathNotifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonIdNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DateOfDeath = table.Column<DateOnly>(type: "date", nullable: false),
                    NotifiedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    ReportedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Channel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeathNotifications", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeathNotifications_PlanId_PersonIdNumber",
                table: "DeathNotifications",
                columns: new[] { "PlanId", "PersonIdNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeathNotifications");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "PaymentInstructions");

            migrationBuilder.DropColumn(
                name: "PaymentsStopAfter",
                table: "IncomeSchedules");
        }
    }
}
