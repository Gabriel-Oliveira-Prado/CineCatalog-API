using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProfileIdentityAndActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NameKey",
                table: "Users",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "AccountActivity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MovieId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ActivityAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountActivity", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountActivity_Movies_MovieId",
                        column: x => x.MovieId,
                        principalTable: "Movies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AccountActivity_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                UPDATE Users SET NameKey = UPPER(LTRIM(RTRIM(Name)));
                IF EXISTS(SELECT 1 FROM Users GROUP BY NameKey HAVING COUNT(*) > 1)
                    THROW 51000, 'Resolva os nomes de usuario duplicados antes da migracao.', 1;
                INSERT INTO AccountActivity (Id, UserId, MovieId, Kind, ActivityAt)
                    SELECT NEWID(), UserId, MovieId, 'reviewed', CreatedAt FROM Reviews
                    UNION ALL SELECT NEWID(), UserId, MovieId, 'reviewEdited', UpdatedAt FROM Reviews WHERE UpdatedAt IS NOT NULL
                    UNION ALL SELECT NEWID(), UserId, MovieId, 'saved', AddedAt FROM WatchlistEntries;
                """);
            migrationBuilder.CreateIndex(
                name: "IX_Users_NameKey",
                table: "Users",
                column: "NameKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountActivity_MovieId",
                table: "AccountActivity",
                column: "MovieId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountActivity_UserId_ActivityAt_Id",
                table: "AccountActivity",
                columns: new[] { "UserId", "ActivityAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountActivity");

            migrationBuilder.DropIndex(
                name: "IX_Users_NameKey",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "NameKey",
                table: "Users");
        }
    }
}
