// #Cythisiax Added - F14 persistent currency and market sale ledger (fork CharacterCurrency/MarketSystem/AddLegionDenarii migrations, merged)
using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class F14CurrencyMarketSale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "character_currency",
                columns: table => new
                {
                    character_currency_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    character_name = table.Column<string>(type: "text", nullable: false),
                    bottlecaps = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    ncr_dollars = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    silver = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    gold = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    legion_denarii = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    prewar_money = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_currency", x => x.character_currency_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_character_currency_player_id_character_name",
                table: "character_currency",
                columns: new[] { "player_id", "character_name" },
                unique: true);

            migrationBuilder.CreateTable(
                name: "market_sale",
                columns: table => new
                {
                    market_sale_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    listing_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_proto = table.Column<string>(type: "text", nullable: false),
                    price = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    currency = table.Column<string>(type: "text", nullable: false),
                    seller_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seller_name = table.Column<string>(type: "text", nullable: false),
                    buyer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    buyer_name = table.Column<string>(type: "text", nullable: false),
                    sold_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_market_sale", x => x.market_sale_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_market_sale_sold_at",
                table: "market_sale",
                column: "sold_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "market_sale");

            migrationBuilder.DropTable(name: "character_currency");
        }
    }
}
