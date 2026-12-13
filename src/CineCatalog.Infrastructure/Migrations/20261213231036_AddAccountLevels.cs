using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "AccessLevel",
                table: "Users",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_AccessLevel",
                table: "Users",
                sql: "[AccessLevel] IN (1, 2)");

            // Migra permissões existentes, sem vincular o código a contas de um ambiente específico.
            migrationBuilder.Sql("""
                UPDATE u SET AccessLevel = 2
                FROM Users AS u
                JOIN UserScreenRules AS r ON r.UserId = u.Id
                WHERE r.ScreenKey = 'admin' AND r.Allowed = 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Restaura o modelo anterior sem devolver privilégios a contas rebaixadas.
            migrationBuilder.Sql("""
                UPDATE r SET Allowed = 0, Visible = 0
                FROM UserScreenRules AS r
                JOIN Users AS u ON u.Id = r.UserId
                WHERE r.ScreenKey = 'admin' AND u.AccessLevel = 1 AND r.Allowed = 1;

                INSERT INTO UserScreenRules (UserId, ScreenKey, Allowed, Visible)
                SELECT u.Id, 'admin', 1, 1
                FROM Users AS u
                WHERE u.AccessLevel = 2 AND NOT EXISTS (
                    SELECT 1 FROM UserScreenRules AS r WHERE r.UserId = u.Id AND r.ScreenKey = 'admin'
                );
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_AccessLevel",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AccessLevel",
                table: "Users");
        }
    }
}
