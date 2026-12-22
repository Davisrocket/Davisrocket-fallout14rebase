// #Cythisiax Added - F14 persistent player data (character_player_data) and persistent spawn tables (persistent_entity/tile/decal), fork MisfitsPersistence migration. atm_placement already comes from F14FactionRankAtm.
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class F14PersistentPlayerData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "character_player_data",
                columns: table => new
                {
                    character_player_data_id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    player_id = table.Column<Guid>(type: "TEXT", nullable: false),
                    character_name = table.Column<string>(type: "TEXT", nullable: false),
                    strength = table.Column<int>(type: "INTEGER", nullable: false),
                    perception = table.Column<int>(type: "INTEGER", nullable: false),
                    endurance = table.Column<int>(type: "INTEGER", nullable: false),
                    charisma = table.Column<int>(type: "INTEGER", nullable: false),
                    intelligence = table.Column<int>(type: "INTEGER", nullable: false),
                    agility = table.Column<int>(type: "INTEGER", nullable: false),
                    luck = table.Column<int>(type: "INTEGER", nullable: false),
                    mob_kills = table.Column<int>(type: "INTEGER", nullable: false),
                    deaths = table.Column<int>(type: "INTEGER", nullable: false),
                    rounds_played = table.Column<int>(type: "INTEGER", nullable: false),
                    stats_confirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                    history_log = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_player_data", x => x.character_player_data_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_character_player_data_player_id_character_name",
                table: "character_player_data",
                columns: new[] { "player_id", "character_name" },
                unique: true);

            migrationBuilder.CreateTable(
                name: "persistent_entity",
                columns: table => new
                {
                    persistent_entity_id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    persistence_id = table.Column<string>(type: "TEXT", nullable: false),
                    prototype_id = table.Column<string>(type: "TEXT", nullable: false),
                    x = table.Column<float>(type: "REAL", nullable: false),
                    y = table.Column<float>(type: "REAL", nullable: false),
                    rotation_degrees = table.Column<double>(type: "REAL", nullable: false),
                    spawned_by = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_persistent_entity", x => x.persistent_entity_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_persistent_entity_persistence_id",
                table: "persistent_entity",
                column: "persistence_id",
                unique: true);

            migrationBuilder.CreateTable(
                name: "persistent_tile",
                columns: table => new
                {
                    persistent_tile_id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    persistence_id = table.Column<string>(type: "TEXT", nullable: false),
                    tile_def_name = table.Column<string>(type: "TEXT", nullable: false),
                    x = table.Column<float>(type: "REAL", nullable: false),
                    y = table.Column<float>(type: "REAL", nullable: false),
                    rotation_mirroring = table.Column<int>(type: "INTEGER", nullable: false),
                    spawned_by = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_persistent_tile", x => x.persistent_tile_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_persistent_tile_persistence_id",
                table: "persistent_tile",
                column: "persistence_id",
                unique: true);

            migrationBuilder.CreateTable(
                name: "persistent_decal",
                columns: table => new
                {
                    persistent_decal_id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    persistence_id = table.Column<string>(type: "TEXT", nullable: false),
                    decal_id = table.Column<string>(type: "TEXT", nullable: false),
                    x = table.Column<float>(type: "REAL", nullable: false),
                    y = table.Column<float>(type: "REAL", nullable: false),
                    rotation = table.Column<float>(type: "REAL", nullable: false),
                    color_argb = table.Column<int>(type: "INTEGER", nullable: false),
                    z_index = table.Column<int>(type: "INTEGER", nullable: false),
                    cleanable = table.Column<bool>(type: "INTEGER", nullable: false),
                    spawned_by = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_persistent_decal", x => x.persistent_decal_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_persistent_decal_persistence_id",
                table: "persistent_decal",
                column: "persistence_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "persistent_decal");

            migrationBuilder.DropTable(name: "persistent_tile");

            migrationBuilder.DropTable(name: "persistent_entity");

            migrationBuilder.DropTable(name: "character_player_data");
        }
    }
}
