using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Astra.Core.Migrations
{
    /// <inheritdoc />
    public partial class FixUploads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContentType",
                table: "Uploads",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Extension",
                table: "Uploads",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "UploaderId",
                table: "Uploads",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContentType",
                table: "Uploads");

            migrationBuilder.DropColumn(
                name: "Extension",
                table: "Uploads");

            migrationBuilder.DropColumn(
                name: "UploaderId",
                table: "Uploads");
        }
    }
}
