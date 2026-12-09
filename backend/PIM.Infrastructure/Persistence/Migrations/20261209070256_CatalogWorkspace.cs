using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PIM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogWorkspace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttributesJson",
                table: "Products",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<byte[]>(
                name: "Content",
                table: "MediaAssets",
                type: "BLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "MediaAssets",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "MediaAssets",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Action",
                table: "ExceptionCases",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DueAt",
                table: "ExceptionCases",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Owner",
                table: "ExceptionCases",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CatalogFamilies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    LegalEntityId = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Label = table.Column<string>(type: "TEXT", nullable: false),
                    RulesJson = table.Column<string>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogFamilies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogFamilies_LegalEntityId_Code",
                table: "CatalogFamilies",
                columns: new[] { "LegalEntityId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogFamilies");

            migrationBuilder.DropColumn(
                name: "AttributesJson",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Content",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "Action",
                table: "ExceptionCases");

            migrationBuilder.DropColumn(
                name: "DueAt",
                table: "ExceptionCases");

            migrationBuilder.DropColumn(
                name: "Owner",
                table: "ExceptionCases");
        }
    }
}
