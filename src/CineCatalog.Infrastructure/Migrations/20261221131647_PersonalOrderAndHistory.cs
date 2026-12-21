using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PersonalOrderAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WatchedMovies_UserId_At",
                table: "WatchedMovies");

            migrationBuilder.AddColumn<long>(
                name: "OrderVersion",
                table: "MovieLists",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "Position",
                table: "MovieListItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // A ordem inicial é a mesma que o perfil público usava antes desta migração.
            migrationBuilder.Sql("""
                WITH positions AS (
                    SELECT i.MovieListId, i.MoviesId,
                           ROW_NUMBER() OVER (PARTITION BY i.MovieListId ORDER BY m.Title, m.Id) - 1 AS NewPosition
                    FROM MovieListItems i INNER JOIN Movies m ON m.Id = i.MoviesId
                )
                UPDATE MovieListItems SET Position = (
                    SELECT NewPosition FROM positions p
                    WHERE p.MovieListId = MovieListItems.MovieListId AND p.MoviesId = MovieListItems.MoviesId
                );
                """);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActivityAt",
                table: "Reviews",
                type: "datetime2",
                nullable: false,
                computedColumnSql: "COALESCE([UpdatedAt], [CreatedAt])");

            migrationBuilder.CreateIndex(
                name: "IX_WatchedMovies_UserId_At_MovieId",
                table: "WatchedMovies",
                columns: new[] { "UserId", "At", "MovieId" });

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId_ActivityAt_Id",
                table: "Reviews",
                columns: new[] { "UserId", "ActivityAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_MovieListItems_MovieListId_Position",
                table: "MovieListItems",
                columns: new[] { "MovieListId", "Position" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WatchedMovies_UserId_At_MovieId",
                table: "WatchedMovies");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_UserId_ActivityAt_Id",
                table: "Reviews");

            migrationBuilder.DropIndex(
                name: "IX_MovieListItems_MovieListId_Position",
                table: "MovieListItems");

            migrationBuilder.DropColumn(
                name: "ActivityAt",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "OrderVersion",
                table: "MovieLists");

            migrationBuilder.DropColumn(
                name: "Position",
                table: "MovieListItems");

            migrationBuilder.CreateIndex(
                name: "IX_WatchedMovies_UserId_At",
                table: "WatchedMovies",
                columns: new[] { "UserId", "At" });
        }
    }
}
