using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AnonymousBehaviorSamples : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BehaviorSamples",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Visit = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Step = table.Column<int>(type: "int", nullable: false),
                    Page = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Device = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    X = table.Column<int>(type: "int", nullable: false),
                    Y = table.Column<int>(type: "int", nullable: false),
                    Seconds = table.Column<int>(type: "int", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BehaviorSamples", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BehaviorSamples_RecordedAt",
                table: "BehaviorSamples",
                column: "RecordedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BehaviorSamples");
        }
    }
}
