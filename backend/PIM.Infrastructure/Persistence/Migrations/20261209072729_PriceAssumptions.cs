using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PIM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PriceAssumptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MinimumMarginRate",
                table: "Products",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "OtherCostsMinor",
                table: "Products",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MinimumMarginRate",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "OtherCostsMinor",
                table: "Products");
        }
    }
}
