using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HammerBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOtherExpensesToAnnualForecast : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM01",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM02",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM03",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM04",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM05",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM06",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM07",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM08",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM09",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM10",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM11",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherExpensesM12",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OtherExpensesM01",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM02",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM03",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM04",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM05",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM06",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM07",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM08",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM09",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM10",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM11",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherExpensesM12",
                table: "AnnualForecasts");
        }
    }
}
