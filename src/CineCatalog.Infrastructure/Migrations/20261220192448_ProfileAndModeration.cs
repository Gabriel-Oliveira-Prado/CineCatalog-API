using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProfileAndModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProfileRecommendations",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    MovieId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfileRecommendations", x => new { x.UserId, x.Position });
                    table.CheckConstraint("CK_Recommendation_Position", "[Position] BETWEEN 0 AND 7");
                    table.ForeignKey(
                        name: "FK_ProfileRecommendations_Movies_MovieId",
                        column: x => x.MovieId,
                        principalTable: "Movies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProfileRecommendations_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId_CreatedAt_Id",
                table: "Reviews",
                columns: new[] { "UserId", "CreatedAt", "Id" },
                descending: new[] { false, true, false },
                filter: "[Comment] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_ProfileRecommendations_MovieId",
                table: "ProfileRecommendations",
                column: "MovieId");

            migrationBuilder.CreateIndex(
                name: "IX_ProfileRecommendations_UserId_MovieId",
                table: "ProfileRecommendations",
                columns: new[] { "UserId", "MovieId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProfileRecommendations");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_UserId_CreatedAt_Id",
                table: "Reviews");
        }
    }
}
