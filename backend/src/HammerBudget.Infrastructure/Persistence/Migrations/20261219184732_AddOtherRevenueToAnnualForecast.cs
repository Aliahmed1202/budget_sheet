using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HammerBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOtherRevenueToAnnualForecast : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM01",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM02",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM03",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM04",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM05",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM06",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM07",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM08",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM09",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM10",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM11",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueCogsM12",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM01",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM02",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM03",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM04",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM05",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM06",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM07",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM08",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM09",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM10",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM11",
                table: "AnnualForecasts",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherRevenueSalesM12",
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
                name: "OtherRevenueCogsM01",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM02",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM03",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM04",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM05",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM06",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM07",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM08",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM09",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM10",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM11",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueCogsM12",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM01",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM02",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM03",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM04",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM05",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM06",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM07",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM08",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM09",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM10",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM11",
                table: "AnnualForecasts");

            migrationBuilder.DropColumn(
                name: "OtherRevenueSalesM12",
                table: "AnnualForecasts");
        }
    }
}
