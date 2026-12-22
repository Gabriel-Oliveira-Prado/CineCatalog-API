using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SocialThreadsAndRatings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reviews_MovieId",
                table: "Reviews");

            migrationBuilder.AddColumn<Guid>(
                name: "MentionId",
                table: "Reviews",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Director",
                table: "Movies",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150);

            migrationBuilder.AddColumn<long>(
                name: "RatingTotal",
                table: "Movies",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            // Usa as notas originais: multiplicar a média arredondada perderia precisão.
            migrationBuilder.Sql("""
                UPDATE m SET RatingTotal = t.Points, ReviewsCount = t.N
                FROM Movies m JOIN (
                    SELECT MovieId, SUM(CONVERT(bigint, Rating)) AS Points, COUNT(*) AS N
                    FROM Reviews GROUP BY MovieId
                ) t ON m.Id = t.MovieId;
                """);

            migrationBuilder.CreateTable(
                name: "ReviewReplies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    HasSpoiler = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewReplies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewReplies_Reviews_ReviewId",
                        column: x => x.ReviewId,
                        principalTable: "Reviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReviewReplies_Users_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ReviewReplies_Users_MentionId",
                        column: x => x.MentionId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_MentionId",
                table: "Reviews",
                column: "MentionId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_MovieId_CreatedAt_Id",
                table: "Reviews",
                columns: new[] { "MovieId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReplies_AuthorId",
                table: "ReviewReplies",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReplies_MentionId_CreatedAt_Id",
                table: "ReviewReplies",
                columns: new[] { "MentionId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReplies_ReviewId_CreatedAt_Id",
                table: "ReviewReplies",
                columns: new[] { "ReviewId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.AddForeignKey(
                name: "FK_Reviews_Users_MentionId",
                table: "Reviews",
                column: "MentionId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reviews_Users_MentionId",
                table: "Reviews");

            migrationBuilder.DropTable(
                name: "ReviewReplies");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_MentionId",
                table: "Reviews");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_MovieId_CreatedAt_Id",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "MentionId",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "RatingTotal",
                table: "Movies");

            migrationBuilder.AlterColumn<string>(
                name: "Director",
                table: "Movies",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_MovieId",
                table: "Reviews",
                column: "MovieId");
        }
    }
}
