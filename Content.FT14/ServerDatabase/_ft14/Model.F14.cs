// #Cythisiax Added - the fork's tables, moved out of Wizden's Model.cs unchanged. Compiled into Content.Server.Database
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net;
using System.Text.Json;
using Content.Shared.Database;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database
{
    public abstract partial class ServerDbContext
    {
        // #Cythisiax Added - F14 persistent currency and market sale ledger
// #Cythisiax Added - F14 faction rank and ATM placement persistence (ported from fork)
        public DbSet<AtmPlacement> AtmPlacement { get; set; } = default!; // #Misfits Change - Persistent ATM placements
        // #Cythisiax Added - F14 persistent player data (SPECIAL mirror, kills, deaths, history) and admin-placed persistent world objects
        public DbSet<CharacterPlayerData> CharacterPlayerData { get; set; } = default!;
        public DbSet<PersistentEntity> PersistentEntity { get; set; } = default!;
        public DbSet<PersistentTile> PersistentTile { get; set; } = default!;
        public DbSet<PersistentDecal> PersistentDecal { get; set; } = default!;
        public DbSet<FactionCharacterRank> FactionCharacterRank { get; set; } = default!; // #Cythisiax Added - per-character faction rank (held pick + leadership grant)
        public DbSet<FactionCharacterKit> FactionCharacterKit { get; set; } = default!; // #Cythisiax Added - per-character custom loadout kit per job
        public DbSet<F14ProfileScale> F14ProfileScale { get; set; } = default!; // #Cythisiax Added - height and weight sliders, one row per character
        public DbSet<CharacterCurrency> CharacterCurrency { get; set; } = default!;
        public DbSet<MarketSale> MarketSale { get; set; } = default!;
        public DbSet<HelpTicketEvent> HelpTicketEvent { get; set; } = default!; // #Cythisiax Added - ahelp ticket audit log

        private static void ConfigureF14(ModelBuilder modelBuilder)
        {
            // #Cythisiax Added - F14 currency unique key and market sale sold-at index
            modelBuilder.Entity<CharacterCurrency>()
                .HasIndex(c => new { c.PlayerId, c.CharacterName })
                .IsUnique();

            modelBuilder.Entity<MarketSale>()
                .HasIndex(s => s.SoldAt);

            // #Cythisiax Added - ahelp ticket audit log, queried by player and time
            modelBuilder.Entity<HelpTicketEvent>()
                .HasIndex(e => e.PlayerId);

            modelBuilder.Entity<HelpTicketEvent>()
                .HasIndex(e => e.OccurredAt);

// #Cythisiax Added - F14 faction rank and ATM placement persistence (ported from fork)
            modelBuilder.Entity<FactionCharacterRank>()
                .HasIndex(r => new { r.PlayerId, r.CharacterName, r.Ladder })
                .IsUnique();

            modelBuilder.Entity<AtmPlacement>()
                .HasIndex(a => a.PlacementKey)
                .IsUnique();

            // #Cythisiax Added - height and weight sliders: the row belongs to the character's profile row and goes with it
            modelBuilder.Entity<F14ProfileScale>()
                .HasOne<Profile>()
                .WithOne()
                .HasForeignKey<F14ProfileScale>(s => s.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            // #Cythisiax Added - F14 persistent player data: one row per player-character pair
            modelBuilder.Entity<CharacterPlayerData>()
                .HasIndex(c => new { c.PlayerId, c.CharacterName })
                .IsUnique();

            // #Cythisiax Added - F14 persistent spawn: unique persistence ids for admin-placed world objects
            modelBuilder.Entity<PersistentEntity>()
                .HasIndex(e => e.PersistenceId)
                .IsUnique();

            modelBuilder.Entity<PersistentTile>()
                .HasIndex(t => t.PersistenceId)
                .IsUnique();

            modelBuilder.Entity<PersistentDecal>()
                .HasIndex(d => d.PersistenceId)
                .IsUnique();

            // #Cythisiax Added - one custom kit per character per job
            modelBuilder.Entity<FactionCharacterKit>()
                .HasIndex(k => new { k.PlayerId, k.CharacterName, k.Job })
                .IsUnique();
        }
    }

    // #Cythisiax Added - F14 persistent currency and market sale ledger (ported from fork Content.Server.Database/Model.cs)
    // #Misfits Change - Persistent bottle-cap balance per character, stored in the database.
    [Table("character_currency")]
    public sealed class CharacterCurrency
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>
        /// The player's user ID (Guid form of NetUserId).
        /// </summary>
        [Required]
        public Guid PlayerId { get; set; }

        /// <summary>
        /// The in-game character name this balance belongs to.
        /// </summary>
        [Required]
        public string CharacterName { get; set; } = null!;

        /// <summary>
        /// Persistent Bottle Caps balance.
        /// </summary>
        public int Bottlecaps { get; set; }

        // #Cythisiax Add - Persistent multi-currency balances for the free market
        /// <summary>Persistent NCR Dollars balance (3 NCR = 1 cap).</summary>
        public int NcrDollars { get; set; }

        /// <summary>Persistent Silver balance (4 silver = 1 cap).</summary>
        public int Silver { get; set; }

        /// <summary>Persistent Gold balance (2 gold = 1 cap).</summary>
        public int Gold { get; set; }

        // #Nuclear14 Add - Persistent Legion Denarii / pre-war money balances
        /// <summary>Persistent Legion Denarii balance.</summary>
        public int LegionDenarii { get; set; }

        /// <summary>Persistent Pre-War Money balance.</summary>
        public int PrewarMoney { get; set; }
    }

    // #Cythisiax Add - Market completed-sale ledger for cross-round stats and audit
    [Table("market_sale")]
    public sealed class MarketSale
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>The listing this sale completed.</summary>
        public Guid ListingId { get; set; }

        [Required]
        public string ItemProto { get; set; } = null!;

        public int Price { get; set; }

        [Required]
        public string Currency { get; set; } = null!;

        [Required]
        public Guid SellerId { get; set; }

        [Required]
        public string SellerName { get; set; } = null!;

        [Required]
        public Guid BuyerId { get; set; }

        [Required]
        public string BuyerName { get; set; } = null!;

        [Required]
        public DateTime SoldAt { get; set; }
    }

// #Cythisiax Added - F14 faction rank and ATM placement persistence (ported from fork)
    // #Misfits Change - Admin-placed ATM terminal position that respawns every round.
    [Table("atm_placement")]
    public sealed class AtmPlacement
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>Unique key in format "MapName:TileX:TileY".</summary>
        [Required]
        public string PlacementKey { get; set; } = null!;

        [Required]
        public string PrototypeId { get; set; } = null!;

        public string MapName { get; set; } = string.Empty;
        public int TileX { get; set; }
        public int TileY { get; set; }
    }

// #Cythisiax Added - F14 faction rank and ATM placement persistence (ported from fork)
    // #Cythisiax Added - F14 persistent player data (ported from fork Model.cs). SPECIAL mirror, kill/death/round counters
    // and history log per character.
    [Table("character_player_data")]
    public sealed class CharacterPlayerData
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public Guid PlayerId { get; set; }

        [Required]
        public string CharacterName { get; set; } = null!;

        public int Strength { get; set; } = 5;
        public int Perception { get; set; } = 5;
        public int Endurance { get; set; } = 5;
        public int Charisma { get; set; } = 5;
        public int Intelligence { get; set; } = 5;
        public int Agility { get; set; } = 5;
        public int Luck { get; set; } = 5;

        public int MobKills { get; set; }
        public int Deaths { get; set; }
        public int RoundsPlayed { get; set; }
        public bool StatsConfirmed { get; set; }

        /// <summary>JSON-serialised List&lt;string&gt; of history entries.</summary>
        public string HistoryLog { get; set; } = "[]";
    }

    // #Cythisiax Added - Fallout14 height and weight sliders. Its own table, keyed on the character's profile row, so
    // Wizden's profile table is untouched. It survives renames and is deleted with the character.
    [Table("f14_profile_scale")]
    public sealed class F14ProfileScale
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int ProfileId { get; set; }

        public float Height { get; set; } = 1f;

        public float Width { get; set; } = 1f;
    }

    // #Cythisiax Added - F14 persistent spawn: admin-placed entity that respawns every round (ported from fork)
    [Table("persistent_entity")]
    public sealed class PersistentEntity
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public string PersistenceId { get; set; } = null!;

        [Required]
        public string PrototypeId { get; set; } = null!;

        public float X { get; set; }
        public float Y { get; set; }
        public double RotationDegrees { get; set; }
        public string SpawnedBy { get; set; } = string.Empty;
    }

    // #Cythisiax Added - F14 persistent spawn: admin-placed tile that is restored every round (ported from fork)
    [Table("persistent_tile")]
    public sealed class PersistentTile
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public string PersistenceId { get; set; } = null!;

        [Required]
        public string TileDefName { get; set; } = null!;

        public float X { get; set; }
        public float Y { get; set; }
        public int RotationMirroring { get; set; }
        public string SpawnedBy { get; set; } = string.Empty;
    }

    // #Cythisiax Added - F14 persistent spawn: admin-placed decal that is restored every round (ported from fork)
    [Table("persistent_decal")]
    public sealed class PersistentDecal
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public string PersistenceId { get; set; } = null!;

        [Required]
        public string DecalId { get; set; } = null!;

        public float X { get; set; }
        public float Y { get; set; }
        public float Rotation { get; set; }
        public int ColorArgb { get; set; }
        [Column("z_index")] public int ZIndex { get; set; }
        public bool Cleanable { get; set; }
        public string SpawnedBy { get; set; } = string.Empty;
    }

    // #Cythisiax Added - Faction rank: one row per character per rank ladder. HeldRank is the rank the
    // player picked to wear, GrantedRank is what leadership set through the roster. GrantCapped means
    // leadership set it below what playtime earned, so it's a hard cap until they change it again.
    [Table("faction_character_rank")]
    public sealed class FactionCharacterRank
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public Guid PlayerId { get; set; }

        [Required]
        public string CharacterName { get; set; } = null!;

        [Required]
        public string Ladder { get; set; } = null!;

        public string? HeldRank { get; set; }

        public string? GrantedRank { get; set; }

        public bool GrantCapped { get; set; }
    }

    // #Cythisiax Added - a character's custom loadout kit for one job, Items is the saved kit picks
    public sealed class FactionCharacterKit
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public Guid PlayerId { get; set; }

        [Required]
        public string CharacterName { get; set; } = null!;

        [Required]
        public string Job { get; set; } = null!;

        [Required]
        public string Items { get; set; } = string.Empty;
    }

    // #Cythisiax Added - ahelp ticket audit log, one row per ticket event, same table as the fork
    [Table("help_ticket_event")]
    public sealed class HelpTicketEvent
    {
        [Required, Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>The player who owns the ticket.</summary>
        [Required]
        public Guid PlayerId { get; set; }

        /// <summary>Player name at the time of the event.</summary>
        [Required]
        public string PlayerName { get; set; } = null!;

        /// <summary>Ticket number within its round.</summary>
        [Required]
        public int TicketId { get; set; }

        /// <summary>HelpTicketType as int (AdminHelp=0, MentorHelp=1, the last only in old rows).</summary>
        [Required]
        public int TicketType { get; set; }

        /// <summary>HelpTicketEventType as int.</summary>
        [Required]
        public int EventType { get; set; }

        /// <summary>Null when no admin is involved.</summary>
        public string? AdminName { get; set; }

        public Guid? AdminId { get; set; }

        /// <summary>UTC.</summary>
        [Required]
        public DateTime OccurredAt { get; set; }
    }
}
