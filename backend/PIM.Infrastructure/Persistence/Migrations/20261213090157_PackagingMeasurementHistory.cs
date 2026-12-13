using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PIM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PackagingMeasurementHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PackagingMeasurements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Context = table.Column<string>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    NetWeightKg = table.Column<decimal>(type: "TEXT", nullable: false),
                    GrossWeightKg = table.Column<decimal>(type: "TEXT", nullable: false),
                    LengthCm = table.Column<decimal>(type: "TEXT", nullable: false),
                    WidthCm = table.Column<decimal>(type: "TEXT", nullable: false),
                    HeightCm = table.Column<decimal>(type: "TEXT", nullable: false),
                    BaseUnitsPerPack = table.Column<decimal>(type: "TEXT", nullable: false),
                    Tie = table.Column<int>(type: "INTEGER", nullable: true),
                    Hi = table.Column<int>(type: "INTEGER", nullable: true),
                    SourceReference = table.Column<string>(type: "TEXT", nullable: false),
                    MeasuredAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    MeasuredBy = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    OriginalInputJson = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackagingMeasurements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PackagingMeasurements_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PackagingMeasurements_ProductId_Context_Version",
                table: "PackagingMeasurements",
                columns: new[] { "ProductId", "Context", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PackagingMeasurements");
        }
    }
}
