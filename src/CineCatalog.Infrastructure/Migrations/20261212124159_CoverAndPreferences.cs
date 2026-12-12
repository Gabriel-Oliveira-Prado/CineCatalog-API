using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CoverAndPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProfileCovers",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Png = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfileCovers", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_ProfileCovers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "AppScreens",
                columns: new[] { "Key", "Path", "RequiresAccount", "Title" },
                values: new object[] { "preferences", "/preferencias", true, "Preferências" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProfileCovers");

            migrationBuilder.DeleteData(
                table: "AppScreens",
                keyColumn: "Key",
                keyValue: "preferences");
        }
    }
}
