using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebMS.Migrations
{
    /// <inheritdoc />
    public partial class UpdatedMovieNMovieImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Movies_MovieTypes_TypeId",
                table: "Movies");

            migrationBuilder.DropIndex(
                name: "IX_Movies_TypeId",
                table: "Movies");

            migrationBuilder.DropColumn(
                name: "TypeId",
                table: "Movies");

            migrationBuilder.RenameColumn(
                name: "IsPrimary",
                table: "MovieImages",
                newName: "IsMain");

            migrationBuilder.CreateTable(
                name: "MovieMovieType",
                columns: table => new
                {
                    MoviesId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TypesId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovieMovieType", x => new { x.MoviesId, x.TypesId });
                    table.ForeignKey(
                        name: "FK_MovieMovieType_MovieTypes_TypesId",
                        column: x => x.TypesId,
                        principalTable: "MovieTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MovieMovieType_Movies_MoviesId",
                        column: x => x.MoviesId,
                        principalTable: "Movies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovieMovieType_TypesId",
                table: "MovieMovieType",
                column: "TypesId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovieMovieType");

            migrationBuilder.RenameColumn(
                name: "IsMain",
                table: "MovieImages",
                newName: "IsPrimary");

            migrationBuilder.AddColumn<Guid>(
                name: "TypeId",
                table: "Movies",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Movies_TypeId",
                table: "Movies",
                column: "TypeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Movies_MovieTypes_TypeId",
                table: "Movies",
                column: "TypeId",
                principalTable: "MovieTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
