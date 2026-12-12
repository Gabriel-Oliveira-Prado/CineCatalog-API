using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CineCatalog_API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegisterAppScreens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppScreens",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Path = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    RequiresAccount = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppScreens", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "UserScreenRules",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScreenKey = table.Column<string>(type: "nvarchar(32)", nullable: false),
                    Allowed = table.Column<bool>(type: "bit", nullable: false),
                    Visible = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserScreenRules", x => new { x.UserId, x.ScreenKey });
                    table.CheckConstraint("CK_UserScreenRules_Visibility", "[Allowed] = 1 OR [Visible] = 0");
                    table.ForeignKey(
                        name: "FK_UserScreenRules_AppScreens_ScreenKey",
                        column: x => x.ScreenKey,
                        principalTable: "AppScreens",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserScreenRules_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "AppScreens",
                columns: new[] { "Key", "Path", "RequiresAccount", "Title" },
                values: new object[,]
                {
                    { "activity", "/perfil/atividade", true, "Minha atividade" },
                    { "catalog", "/catalogo", false, "Catálogo" },
                    { "cookies", "/cookies", false, "Cookies" },
                    { "favorites", "/favoritos", true, "Favoritos" },
                    { "home", "/", false, "Início" },
                    { "login", "/login", false, "Entrar" },
                    { "movie", "/filme/:id/:slug?", false, "Filme" },
                    { "notFound", "*", false, "Página não encontrada" },
                    { "privacy", "/privacidade", false, "Privacidade" },
                    { "profile", "/perfil", true, "Meu perfil" },
                    { "publicProfile", "/perfil/:id", false, "Perfil público" },
                    { "register", "/cadastro", false, "Cadastro" },
                    { "settings", "/configuracoes", true, "Configurações da conta" },
                    { "terms", "/termos", false, "Termos de uso" },
                    { "watchlist", "/quero-assistir", true, "Quero assistir" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppScreens_Path",
                table: "AppScreens",
                column: "Path",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserScreenRules_ScreenKey",
                table: "UserScreenRules",
                column: "ScreenKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserScreenRules");

            migrationBuilder.DropTable(
                name: "AppScreens");
        }
    }
}
