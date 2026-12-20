using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CatalogRefreshAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PopularMovies",
                columns: table => new
                {
                    MovieId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PopularMovies", x => x.MovieId);
                    table.ForeignKey(
                        name: "FK_PopularMovies_Movies_MovieId",
                        column: x => x.MovieId,
                        principalTable: "Movies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReports_Resolved_CreatedAt",
                table: "ReviewReports",
                columns: new[] { "Resolved", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Movies_CreatedAt_Id",
                table: "Movies",
                columns: new[] { "CreatedAt", "Id" },
                descending: new[] { true, false });

            migrationBuilder.CreateIndex(
                name: "IX_AdminEvents_CreatedAt_Id",
                table: "AdminEvents",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminEvents_TargetId_CreatedAt",
                table: "AdminEvents",
                columns: new[] { "TargetId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminEvents");

            migrationBuilder.DropTable(
                name: "PopularMovies");

            migrationBuilder.DropIndex(
                name: "IX_ReviewReports_Resolved_CreatedAt",
                table: "ReviewReports");

            migrationBuilder.DropIndex(
                name: "IX_Movies_CreatedAt_Id",
                table: "Movies");
        }
    }
}
