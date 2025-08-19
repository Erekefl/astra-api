using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Astra.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddTelegramSettingsToProject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TelegramBotToken",
                table: "Projects",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TelegramSupportChatId",
                table: "Projects",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TelegramBotToken",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "TelegramSupportChatId",
                table: "Projects");
        }
    }
}
