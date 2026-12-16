using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebMS.Migrations
{
    /// <inheritdoc />
    public partial class MergeFnbTrans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "Transactions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                table: "Transactions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_PaymentReference",
                table: "Transactions",
                column: "PaymentReference",
                unique: true,
                filter: "[PaymentReference] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_Status_ExpiresAt",
                table: "Transactions",
                columns: new[] { "Status", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_PaymentReference",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_Status_ExpiresAt",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                table: "Transactions");
        }
    }
}
