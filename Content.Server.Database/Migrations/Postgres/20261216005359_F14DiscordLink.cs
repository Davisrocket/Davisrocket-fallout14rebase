// #Cythisiax Added - F14 Discord link: player.discord_id plus unique IX_player_discord_id (fork MisfitsDiscordLink migration), generated with dotnet ef
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class F14DiscordLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "discord_id",
                table: "player",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_player_discord_id",
                table: "player",
                column: "discord_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_player_discord_id",
                table: "player");

            migrationBuilder.DropColumn(
                name: "discord_id",
                table: "player");
        }
    }
}
