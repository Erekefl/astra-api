using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Astra.Core.Migrations
{
    /// <inheritdoc />
    public partial class RemoveChatIdFromMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
           
            migrationBuilder.DropForeignKey(
                name: "FK_Messages_Chats_ChatId",
                table: "Messages");
    
            
            migrationBuilder.DropColumn(
                name: "ChatId",
                table: "Messages");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
