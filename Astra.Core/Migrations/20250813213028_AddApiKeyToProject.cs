using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Astra.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddApiKeyToProject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApiKey",
                table: "Projects",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApiKey",
                table: "Projects");
        }
    }
}
