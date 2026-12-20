using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HammerBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOtherExpensesBreakdownToAnnualForecast : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM01",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM02",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM03",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM04",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM05",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM06",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM07",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM08",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM09",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM10",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM11",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepreciationExpensesM12",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM01",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM02",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM03",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM04",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM05",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM06",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM07",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM08",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM09",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM10",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM11",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeGainLossM12",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM01",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM02",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM03",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM04",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM05",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM06",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM07",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM08",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM09",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM10",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM11",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestExpenseM12",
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
                name: "DepreciationExpensesM01",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM02",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM03",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM04",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM05",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM06",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM07",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM08",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM09",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM10",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM11",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "DepreciationExpensesM12",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM01",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM02",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM03",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM04",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM05",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM06",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM07",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM08",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM09",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM10",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM11",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "ExchangeGainLossM12",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM01",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM02",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM03",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM04",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM05",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM06",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM07",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM08",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM09",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM10",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM11",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "InterestExpenseM12",
                table: "AnnualForecasts");
        }
    }
}
