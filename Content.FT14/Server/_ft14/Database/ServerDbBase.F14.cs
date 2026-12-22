// #Cythisiax Added - the fork's queries, moved out of Wizden's ServerDbBase.cs unchanged
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration.Logs;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Utility;

namespace Content.Server.Database
{
    public abstract partial class ServerDbBase
    {
        // #Cythisiax Added - fork personal bunkers: a bunker belongs to a character's profile row, which survives
        // renames but not deletion/recreation. Reads the existing Profile table, no schema change.
        public async Task<int?> GetBunkerProfileIdAsync(NetUserId userId, int slot, string name)
        {
            await using var db = await GetDb();
            return await db.DbContext.Profile
                .Where(p => p.Preference.UserId == userId.UserId && p.Slot == slot && p.CharacterName == name)
                .Select(p => (int?) p.Id).SingleOrDefaultAsync();
        }

        // #Cythisiax Added - F14 Discord link: the Discord account linked to a player (ported from fork)
        public async Task<string?> GetPlayerDiscordIdAsync(NetUserId userId, CancellationToken cancel)
        {
            await using var db = await GetDb(cancel);

            return await db.DbContext.Player
                .Where(p => p.UserId == userId.UserId)
                .Select(p => p.DiscordId)
                .SingleOrDefaultAsync(cancel);
        }

        // #Cythisiax Added - F14 Discord link: links a Discord account, one Discord account per player
        public async Task SetPlayerDiscordIdAsync(NetUserId userId, string discordId)
        {
            await using var db = await GetDb();

            var existingLinkedPlayer = await db.DbContext.Player
                .Where(p => p.DiscordId == discordId && p.UserId != userId.UserId)
                .SingleOrDefaultAsync();

            if (existingLinkedPlayer != null)
                throw new InvalidOperationException("Discord account is already linked to another player account.");

            var record = await db.DbContext.Player
                .SingleOrDefaultAsync(p => p.UserId == userId.UserId);

            if (record == null)
                throw new InvalidOperationException($"No player record exists for {userId}.");

            record.DiscordId = discordId;
            await db.DbContext.SaveChangesAsync();
        }

        // #Cythisiax Added - F14 Discord link: find who a Discord account belongs to
        public async Task<NetUserId?> GetUserIdByDiscordIdAsync(string discordId, CancellationToken cancel)
        {
            await using var db = await GetDb(cancel);

            var userId = await db.DbContext.Player
                .Where(p => p.DiscordId == discordId)
                .Select(p => (Guid?) p.UserId)
                .FirstOrDefaultAsync(cancel);

            return userId == null ? null : new NetUserId(userId.Value);
        }

        // #Cythisiax Added - F14 currency and market sale persistence (ported from fork ServerDbBase.cs)
        public async Task<CharacterCurrency?> GetCharacterCurrencyAsync(
            Guid playerId, string characterName, CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);

            return await db.DbContext.CharacterCurrency
                .Where(c => c.PlayerId == playerId && c.CharacterName == characterName)
                .SingleOrDefaultAsync(cancel);
        }

        public async Task UpsertCharacterCurrencyAsync(
            Guid playerId, string characterName, int bottlecaps,
            int ncrDollars = 0, int silver = 0, int gold = 0, int legionDenarii = 0, int prewarMoney = 0)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.CharacterCurrency
                .Where(c => c.PlayerId == playerId && c.CharacterName == characterName)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                existing.Bottlecaps = bottlecaps;
                existing.NcrDollars = ncrDollars; // #Cythisiax Add
                existing.Silver = silver; // #Cythisiax Add
                existing.Gold = gold; // #Cythisiax Add
                existing.LegionDenarii = legionDenarii; // #Tytos Add, i tire of this ncr favoritism
                existing.PrewarMoney = prewarMoney; // #Tytos Add
            }
            else
            {
                db.DbContext.CharacterCurrency.Add(new CharacterCurrency
                {
                    PlayerId = playerId,
                    CharacterName = characterName,
                    Bottlecaps = bottlecaps,
                    NcrDollars = ncrDollars, // #Cythisiax Add
                    Silver = silver, // #Cythisiax Add
                    Gold = gold, // #Cythisiax Add
                    LegionDenarii = legionDenarii, // #Tytos add
                    PrewarMoney = prewarMoney, // #Tytos add
                });
            }

            await db.DbContext.SaveChangesAsync();
        }

        public async Task AddMarketSaleAsync(MarketSale sale)
        {
            await using var db = await GetDb();
            db.DbContext.MarketSale.Add(sale);
            await db.DbContext.SaveChangesAsync();
        }

        public async Task<List<MarketSale>> GetRecentMarketSalesAsync(int days = 14, CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);
            var since = DateTime.UtcNow.AddDays(-days);
            return await db.DbContext.MarketSale
                .Where(s => s.SoldAt >= since)
                .OrderByDescending(s => s.SoldAt)
                .ToListAsync(cancel);
        }

        // #Cythisiax Added - F14 faction rank and ATM placement persistence (ported from fork)
        public async Task<List<FactionCharacterRank>> GetFactionCharacterRanksAsync(
            Guid playerId, string characterName, CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);

            return await db.DbContext.FactionCharacterRank
                .Where(r => r.PlayerId == playerId && r.CharacterName == characterName)
                .ToListAsync(cancel);
        }

        public async Task UpsertFactionCharacterRankAsync(FactionCharacterRank data)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.FactionCharacterRank
                .Where(r => r.PlayerId == data.PlayerId && r.CharacterName == data.CharacterName && r.Ladder == data.Ladder)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                existing.HeldRank = data.HeldRank;
                existing.GrantedRank = data.GrantedRank;
                existing.GrantCapped = data.GrantCapped;
            }
            else
            {
                db.DbContext.FactionCharacterRank.Add(new FactionCharacterRank
                {
                    PlayerId = data.PlayerId,
                    CharacterName = data.CharacterName,
                    Ladder = data.Ladder,
                    HeldRank = data.HeldRank,
                    GrantedRank = data.GrantedRank,
                    GrantCapped = data.GrantCapped,
                });
            }

            await db.DbContext.SaveChangesAsync();
        }

        // #Cythisiax Added - custom loadout kit, one per character per job
        public async Task<FactionCharacterKit?> GetFactionCharacterKitAsync(
            Guid playerId, string characterName, string job, CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);

            return await db.DbContext.FactionCharacterKit
                .SingleOrDefaultAsync(k => k.PlayerId == playerId && k.CharacterName == characterName && k.Job == job, cancel);
        }

        // #Cythisiax Added - custom loadout kit
        public async Task UpsertFactionCharacterKitAsync(FactionCharacterKit data)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.FactionCharacterKit
                .SingleOrDefaultAsync(k => k.PlayerId == data.PlayerId && k.CharacterName == data.CharacterName && k.Job == data.Job);

            if (existing != null)
            {
                existing.Items = data.Items;
            }
            else
            {
                db.DbContext.FactionCharacterKit.Add(new FactionCharacterKit
                {
                    PlayerId = data.PlayerId,
                    CharacterName = data.CharacterName,
                    Job = data.Job,
                    Items = data.Items,
                });
            }

            await db.DbContext.SaveChangesAsync();
        }

        public async Task<List<AtmPlacement>> GetAllAtmPlacementsAsync(CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);
            return await db.DbContext.AtmPlacement.ToListAsync(cancel);
        }

        public async Task UpsertAtmPlacementAsync(AtmPlacement placement)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.AtmPlacement
                .Where(a => a.PlacementKey == placement.PlacementKey)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                existing.PrototypeId = placement.PrototypeId;
                existing.MapName = placement.MapName;
                existing.TileX = placement.TileX;
                existing.TileY = placement.TileY;
            }
            else
            {
                db.DbContext.AtmPlacement.Add(placement);
            }

            await db.DbContext.SaveChangesAsync();
        }

        public async Task RemoveAtmPlacementAsync(string placementKey)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.AtmPlacement
                .Where(a => a.PlacementKey == placementKey)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                db.DbContext.AtmPlacement.Remove(existing);
                await db.DbContext.SaveChangesAsync();
            }
        }

        // #Cythisiax Added - Fallout14 height and weight sliders for the character in a slot, null when none is saved
        public async Task<F14ProfileScale?> GetProfileScaleAsync(NetUserId userId, int slot)
        {
            await using var db = await GetDb();
            var profileId = await db.DbContext.Profile
                .Where(p => p.Preference.UserId == userId.UserId && p.Slot == slot)
                .Select(p => (int?) p.Id).SingleOrDefaultAsync();
            if (profileId == null)
                return null;
            return await db.DbContext.F14ProfileScale.AsNoTracking()
                .SingleOrDefaultAsync(s => s.ProfileId == profileId.Value);
        }

        // #Cythisiax Added - saves them, false when the slot has no character row (yet)
        public async Task<bool> SetProfileScaleAsync(NetUserId userId, int slot, string name, float height, float width)
        {
            await using var db = await GetDb();
            var profileId = await db.DbContext.Profile
                .Where(p => p.Preference.UserId == userId.UserId && p.Slot == slot && p.CharacterName == name)
                .Select(p => (int?) p.Id).SingleOrDefaultAsync();
            if (profileId == null)
                return false;

            var row = await db.DbContext.F14ProfileScale.SingleOrDefaultAsync(s => s.ProfileId == profileId.Value);
            if (row == null)
            {
                row = new F14ProfileScale { ProfileId = profileId.Value };
                db.DbContext.F14ProfileScale.Add(row);
            }

            row.Height = height;
            row.Width = width;
            await db.DbContext.SaveChangesAsync();
            return true;
        }

        // #Cythisiax Added - F14 persistent player data (ported from fork ServerDbBase.cs)
        public async Task<CharacterPlayerData?> GetCharacterPlayerDataAsync(
            Guid playerId, string characterName, CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);

            return await db.DbContext.CharacterPlayerData
                .Where(c => c.PlayerId == playerId && c.CharacterName == characterName)
                .SingleOrDefaultAsync(cancel);
        }

        public async Task UpsertCharacterPlayerDataAsync(CharacterPlayerData data)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.CharacterPlayerData
                .Where(c => c.PlayerId == data.PlayerId && c.CharacterName == data.CharacterName)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                existing.Strength = data.Strength;
                existing.Perception = data.Perception;
                existing.Endurance = data.Endurance;
                existing.Charisma = data.Charisma;
                existing.Intelligence = data.Intelligence;
                existing.Agility = data.Agility;
                existing.Luck = data.Luck;
                existing.MobKills = data.MobKills;
                existing.Deaths = data.Deaths;
                existing.RoundsPlayed = data.RoundsPlayed;
                existing.StatsConfirmed = data.StatsConfirmed;
                existing.HistoryLog = data.HistoryLog;
            }
            else
            {
                db.DbContext.CharacterPlayerData.Add(data);
            }

            await db.DbContext.SaveChangesAsync();
        }

        // #Cythisiax Added - F14 persistent spawn: admin-placed entities, tiles and decals (ported from fork ServerDbBase.cs)
        public async Task<List<PersistentEntity>> GetAllPersistentEntitiesAsync(CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);
            return await db.DbContext.PersistentEntity.ToListAsync(cancel);
        }

        public async Task UpsertPersistentEntityAsync(PersistentEntity entity)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.PersistentEntity
                .Where(e => e.PersistenceId == entity.PersistenceId)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                existing.PrototypeId = entity.PrototypeId;
                existing.X = entity.X;
                existing.Y = entity.Y;
                existing.RotationDegrees = entity.RotationDegrees;
                existing.SpawnedBy = entity.SpawnedBy;
            }
            else
            {
                db.DbContext.PersistentEntity.Add(entity);
            }

            await db.DbContext.SaveChangesAsync();
        }

        public async Task RemovePersistentEntityAsync(string persistenceId)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.PersistentEntity
                .Where(e => e.PersistenceId == persistenceId)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                db.DbContext.PersistentEntity.Remove(existing);
                await db.DbContext.SaveChangesAsync();
            }
        }

        public async Task<List<PersistentTile>> GetAllPersistentTilesAsync(CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);
            return await db.DbContext.PersistentTile.ToListAsync(cancel);
        }

        public async Task UpsertPersistentTileAsync(PersistentTile tile)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.PersistentTile
                .Where(t => t.PersistenceId == tile.PersistenceId)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                existing.TileDefName = tile.TileDefName;
                existing.X = tile.X;
                existing.Y = tile.Y;
                existing.RotationMirroring = tile.RotationMirroring;
                existing.SpawnedBy = tile.SpawnedBy;
            }
            else
            {
                db.DbContext.PersistentTile.Add(tile);
            }

            await db.DbContext.SaveChangesAsync();
        }

        public async Task RemovePersistentTileAsync(string persistenceId)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.PersistentTile
                .Where(t => t.PersistenceId == persistenceId)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                db.DbContext.PersistentTile.Remove(existing);
                await db.DbContext.SaveChangesAsync();
            }
        }

        public async Task RemovePersistentTilesAsync(IEnumerable<string> persistenceIds)
        {
            await using var db = await GetDb();
            var idList = persistenceIds.ToList();

            var toRemove = await db.DbContext.PersistentTile
                .Where(t => idList.Contains(t.PersistenceId))
                .ToListAsync();

            if (toRemove.Count > 0)
            {
                db.DbContext.PersistentTile.RemoveRange(toRemove);
                await db.DbContext.SaveChangesAsync();
            }
        }

        public async Task<List<PersistentDecal>> GetAllPersistentDecalsAsync(CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);
            return await db.DbContext.PersistentDecal.ToListAsync(cancel);
        }

        public async Task UpsertPersistentDecalAsync(PersistentDecal decal)
        {
            await using var db = await GetDb();

            var existing = await db.DbContext.PersistentDecal
                .Where(d => d.PersistenceId == decal.PersistenceId)
                .SingleOrDefaultAsync();

            if (existing != null)
            {
                existing.DecalId = decal.DecalId;
                existing.X = decal.X;
                existing.Y = decal.Y;
                existing.Rotation = decal.Rotation;
                existing.ColorArgb = decal.ColorArgb;
                existing.ZIndex = decal.ZIndex;
                existing.Cleanable = decal.Cleanable;
                existing.SpawnedBy = decal.SpawnedBy;
            }
            else
            {
                db.DbContext.PersistentDecal.Add(decal);
            }

            await db.DbContext.SaveChangesAsync();
        }

        public async Task RemovePersistentDecalsAsync(IEnumerable<string> persistenceIds)
        {
            await using var db = await GetDb();
            var idList = persistenceIds.ToList();

            var toRemove = await db.DbContext.PersistentDecal
                .Where(d => idList.Contains(d.PersistenceId))
                .ToListAsync();

            if (toRemove.Count > 0)
            {
                db.DbContext.PersistentDecal.RemoveRange(toRemove);
                await db.DbContext.SaveChangesAsync();
            }
        }

        // #Cythisiax Added - Faction roster: all holders of any of the given job whitelists (ported from fork)
        public async Task<List<JobWhitelistHolder>> GetJobWhitelistHolders(
            IReadOnlyCollection<string> roles,
            CancellationToken cancel)
        {
            await using var db = await GetDb(cancel);
            var roleList = roles.ToList();
            var rows = await db.DbContext.RoleWhitelists
                .Where(w => roleList.Contains(w.RoleId))
                .Select(w => new { w.PlayerUserId, w.Player.LastSeenUserName, w.RoleId })
                .ToListAsync(cancel);

            return rows
                .Select(r => new JobWhitelistHolder(r.PlayerUserId, r.LastSeenUserName, r.RoleId))
                .ToList();
        }

        // #Cythisiax Added - admin log name filters for the ahelp ticket audit window, both match the message text
        private static IQueryable<AdminLog> FilterAdminLogNames(IQueryable<AdminLog> query, LogFilter filter)
        {
            if (!string.IsNullOrWhiteSpace(filter.PlayerName))
            {
                var player = filter.PlayerName.ToLower();
                query = query.Where(log => log.Message.ToLower().Contains(player));
            }

            if (!string.IsNullOrWhiteSpace(filter.AdminName))
            {
                var admin = filter.AdminName.ToLower();
                query = query.Where(log => log.Message.ToLower().Contains(admin));
            }

            return query;
        }

        // #Cythisiax Added - ahelp ticket audit log (ported from fork)
        public async Task AddHelpTicketEventAsync(HelpTicketEvent ticketEvent)
        {
            await using var db = await GetDb();
            db.DbContext.HelpTicketEvent.Add(ticketEvent);
            await db.DbContext.SaveChangesAsync();
        }

        // newest first, with the total number of matching rows for paging
        public async Task<(List<HelpTicketEvent> Events, int TotalCount)> GetHelpTicketEventsAsync(
            Guid? playerId,
            int limit,
            int offset,
            string? playerName,
            string? adminName,
            Guid? adminId,
            DateTime? startDate,
            DateTime? endDate,
            CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);

            var query = db.DbContext.HelpTicketEvent.AsNoTracking();

            if (playerId != null)
                query = query.Where(e => e.PlayerId == playerId.Value);

            if (!string.IsNullOrWhiteSpace(playerName))
            {
                var lower = playerName.ToLower();
                query = query.Where(e => e.PlayerName.ToLower().Contains(lower));
            }

            if (!string.IsNullOrWhiteSpace(adminName))
            {
                var lower = adminName.ToLower();
                query = query.Where(e => e.AdminName != null && e.AdminName.ToLower().Contains(lower));
            }

            if (adminId != null)
                query = query.Where(e => e.AdminId == adminId.Value);

            if (startDate != null)
            {
                var start = startDate.Value.ToUniversalTime();
                query = query.Where(e => e.OccurredAt >= start);
            }

            if (endDate != null)
            {
                var end = endDate.Value.ToUniversalTime();
                query = query.Where(e => e.OccurredAt <= end);
            }

            var total = await query.CountAsync(cancel);
            var events = await query
                .OrderByDescending(e => e.OccurredAt)
                .ThenByDescending(e => e.Id)
                .Skip(offset)
                .Take(limit)
                .ToListAsync(cancel);

            foreach (var e in events)
            {
                e.OccurredAt = NormalizeDatabaseTime(e.OccurredAt);
            }

            return (events, total);
        }

        // ahelp tickets claimed and resolved per admin, and how many were opened and answered in the period
        public async Task<(List<AdminStatEntry> Stats, TicketPeriodSummary Summary)> GetAdminStatisticsAsync(
            DateTime? startDate,
            DateTime? endDate,
            CancellationToken cancel = default)
        {
            await using var db = await GetDb(cancel);

            var ahelp = (int) HelpTicketType.AdminHelp;
            var query = db.DbContext.HelpTicketEvent.AsNoTracking().Where(e => e.TicketType == ahelp);

            if (startDate != null)
            {
                var start = startDate.Value.ToUniversalTime();
                query = query.Where(e => e.OccurredAt >= start);
            }

            if (endDate != null)
            {
                var end = endDate.Value.ToUniversalTime();
                query = query.Where(e => e.OccurredAt <= end);
            }

            // grouped here, EF can't translate the conditional counts
            var events = await query
                .Select(e => new { e.AdminId, e.AdminName, e.EventType })
                .ToListAsync(cancel);

            var stats = events
                .Where(e => e.AdminId != null && e.AdminName != null)
                .GroupBy(e => new { e.AdminId, e.AdminName })
                .Select(g => new AdminStatEntry(
                    g.Key.AdminName!,
                    g.Key.AdminId!.Value,
                    g.Count(e => e.EventType == (int) HelpTicketEventType.Resolved),
                    g.Count(e => e.EventType == (int) HelpTicketEventType.Claimed)))
                .OrderByDescending(s => s.ResolvedCount)
                .ToList();

            var summary = new TicketPeriodSummary
            {
                AdminHelpCreated = events.Count(e => e.EventType == (int) HelpTicketEventType.Created),
                AdminHelpAnswered = events.Count(e => e.EventType == (int) HelpTicketEventType.Resolved
                    || e.EventType == (int) HelpTicketEventType.AutoResolved),
            };

            return (stats, summary);
        }
    }
}
