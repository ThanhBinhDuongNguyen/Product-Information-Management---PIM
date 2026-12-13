using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PIM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ListingWithdrawalEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "ExportAttempts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalConfirmedBy",
                table: "ExportAttempts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WithdrawalEffectiveAt",
                table: "ExportAttempts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalEvidence",
                table: "ExportAttempts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WithdrawalMappingVersion",
                table: "ExportAttempts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalReason",
                table: "ExportAttempts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WithdrawalRequestedAt",
                table: "ExportAttempts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalRequestedBy",
                table: "ExportAttempts",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Version",
                table: "ExportAttempts");

            migrationBuilder.DropColumn(
                name: "WithdrawalConfirmedBy",
                table: "ExportAttempts");

            migrationBuilder.DropColumn(
                name: "WithdrawalEffectiveAt",
                table: "ExportAttempts");

            migrationBuilder.DropColumn(
                name: "WithdrawalEvidence",
                table: "ExportAttempts");

            migrationBuilder.DropColumn(
                name: "WithdrawalMappingVersion",
                table: "ExportAttempts");

            migrationBuilder.DropColumn(
                name: "WithdrawalReason",
                table: "ExportAttempts");

            migrationBuilder.DropColumn(
                name: "WithdrawalRequestedAt",
                table: "ExportAttempts");

            migrationBuilder.DropColumn(
                name: "WithdrawalRequestedBy",
                table: "ExportAttempts");
        }
    }
}
