using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebMS.Migrations
{
    /// <inheritdoc />
    public partial class MergedDbFnb : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FnbOrderItems_FnbProducts_FnbProductId",
                table: "FnbOrderItems");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "FnbProducts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ProductNameSnapshot",
                table: "FnbOrderItems",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddForeignKey(
                name: "FK_FnbOrderItems_FnbProducts_FnbProductId",
                table: "FnbOrderItems",
                column: "FnbProductId",
                principalTable: "FnbProducts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FnbOrderItems_FnbProducts_FnbProductId",
                table: "FnbOrderItems");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "FnbProducts");

            migrationBuilder.DropColumn(
                name: "ProductNameSnapshot",
                table: "FnbOrderItems");

            migrationBuilder.AddForeignKey(
                name: "FK_FnbOrderItems_FnbProducts_FnbProductId",
                table: "FnbOrderItems",
                column: "FnbProductId",
                principalTable: "FnbProducts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
