using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Annuities.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Queue",
                table: "OutboxMessages",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "IncomeSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdviserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AnnuitantDateOfBirth = table.Column<DateOnly>(type: "date", nullable: false),
                    GrossMonthlyIncome = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FirstPaymentMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    BankAccount_AccountHolder = table.Column<string>(type: "text", nullable: true),
                    BankAccount_AccountNumber = table.Column<string>(type: "text", nullable: true),
                    BankAccount_BranchCode = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncomeSchedules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaymentInstructions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentReference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    DueMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    InstructionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    BankAccount_AccountHolder = table.Column<string>(type: "text", nullable: false),
                    BankAccount_AccountNumber = table.Column<string>(type: "text", nullable: false),
                    BankAccount_BranchCode = table.Column<string>(type: "text", nullable: false),
                    GrossIncome = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AgeOnPaymentDate = table.Column<int>(type: "integer", nullable: false),
                    Tax_AnnualIncome = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Tax_AnnualTax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Tax_Rebates = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Tax_MonthlyTax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Tax_NetMonthlyIncome = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FailureReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentInstructions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaymentRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DueMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    InstructionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RunAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    InstructionCount = table.Column<int>(type: "integer", nullable: false),
                    TotalGross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalTax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalNet = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PlansWithoutBankAccount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentRuns", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IncomeSchedules_PlanId",
                table: "IncomeSchedules",
                column: "PlanId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentInstructions_PaymentReference",
                table: "PaymentInstructions",
                column: "PaymentReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentInstructions_PlanId_DueMonth",
                table: "PaymentInstructions",
                columns: new[] { "PlanId", "DueMonth" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRuns_DueMonth",
                table: "PaymentRuns",
                column: "DueMonth",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IncomeSchedules");

            migrationBuilder.DropTable(
                name: "PaymentInstructions");

            migrationBuilder.DropTable(
                name: "PaymentRuns");

            migrationBuilder.DropColumn(
                name: "Queue",
                table: "OutboxMessages");
        }
    }
}
