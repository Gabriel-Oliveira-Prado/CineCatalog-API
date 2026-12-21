using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenamePlaylistScreen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "AppScreens",
                keyColumn: "Key",
                keyValue: "lists",
                column: "Title",
                value: "Playlists");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "AppScreens",
                keyColumn: "Key",
                keyValue: "lists",
                column: "Title",
                value: "Listas personalizadas");
        }
    }
}
