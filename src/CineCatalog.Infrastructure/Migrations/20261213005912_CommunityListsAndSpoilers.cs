using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CommunityListsAndSpoilers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasSpoiler",
                table: "Reviews",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "FavoriteHighlights",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    MovieId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FavoriteHighlights", x => new { x.UserId, x.Position });
                    table.CheckConstraint("CK_Highlight_Position", "[Position] BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_FavoriteHighlights_Favorites_UserId_MovieId",
                        columns: x => new { x.UserId, x.MovieId },
                        principalTable: "Favorites",
                        principalColumns: new[] { "UserId", "MovieId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Follows",
                columns: table => new
                {
                    FollowerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Follows", x => new { x.FollowerId, x.AuthorId });
                    table.CheckConstraint("CK_Follow_Self", "[FollowerId] <> [AuthorId]");
                    table.ForeignKey(
                        name: "FK_Follows_Users_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Follows_Users_FollowerId",
                        column: x => x.FollowerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MovieLists",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovieLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovieLists_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MovieListItems",
                columns: table => new
                {
                    MovieListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MoviesId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovieListItems", x => new { x.MovieListId, x.MoviesId });
                    table.ForeignKey(
                        name: "FK_MovieListItems_MovieLists_MovieListId",
                        column: x => x.MovieListId,
                        principalTable: "MovieLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MovieListItems_Movies_MoviesId",
                        column: x => x.MoviesId,
                        principalTable: "Movies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "AppScreens",
                columns: new[] { "Key", "Path", "RequiresAccount", "Title" },
                values: new object[,]
                {
                    { "following", "/seguindo", true, "Seguindo" },
                    { "lists", "/listas", true, "Listas personalizadas" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_FavoriteHighlights_UserId_MovieId",
                table: "FavoriteHighlights",
                columns: new[] { "UserId", "MovieId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Follows_AuthorId",
                table: "Follows",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_MovieListItems_MoviesId",
                table: "MovieListItems",
                column: "MoviesId");

            migrationBuilder.CreateIndex(
                name: "IX_MovieLists_UserId_Name",
                table: "MovieLists",
                columns: new[] { "UserId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FavoriteHighlights");

            migrationBuilder.DropTable(
                name: "Follows");

            migrationBuilder.DropTable(
                name: "MovieListItems");

            migrationBuilder.DropTable(
                name: "MovieLists");

            migrationBuilder.DeleteData(
                table: "AppScreens",
                keyColumn: "Key",
                keyValue: "following");

            migrationBuilder.DeleteData(
                table: "AppScreens",
                keyColumn: "Key",
                keyValue: "lists");

            migrationBuilder.DropColumn(
                name: "HasSpoiler",
                table: "Reviews");
        }
    }
}
