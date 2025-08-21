using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Astra.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddOpenAiFileUploadToProject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ApiKey",
                table: "Projects",
                newName: "ProjectApiKey");

            migrationBuilder.AddColumn<string>(
                name: "OpenAiApiKey",
                table: "Projects",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OpenAiApiKey",
                table: "Projects");

            migrationBuilder.RenameColumn(
                name: "ProjectApiKey",
                table: "Projects",
                newName: "ApiKey");
        }
    }
}
