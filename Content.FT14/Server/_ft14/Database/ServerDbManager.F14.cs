// #Cythisiax Added - the fork's database calls, moved out of Wizden's ServerDbManager.cs unchanged
using System.Collections.Immutable;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration.Logs;
using Content.Shared.CCVar;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Database;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Prometheus;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using LogLevel = Robust.Shared.Log.LogLevel;
using MSLogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Content.Server.Database
{
    public partial interface IServerDbManager
    {
        // #Cythisiax Added - fork personal bunkers: the profile row id a bunker is keyed on
        Task<int?> GetBunkerProfileIdAsync(NetUserId userId, int slot, string name);

        // #Cythisiax Added - Faction roster: all holders of any of the given job whitelists.
        Task<List<JobWhitelistHolder>> GetJobWhitelistHolders(
            IReadOnlyCollection<string> roles,
            CancellationToken cancel = default);

        // #Cythisiax Added - F14 currency and market sale persistence
        Task<CharacterCurrency?> GetCharacterCurrencyAsync(Guid playerId, string characterName, CancellationToken cancel = default);
        Task UpsertCharacterCurrencyAsync(Guid playerId, string characterName, int bottlecaps, int ncrDollars = 0, int silver = 0, int gold = 0, int legionDenarii = 0, int prewarMoney = 0);
        // #Cythisiax Added - F14 faction rank and ATM placement persistence (ported from fork)
        Task<List<FactionCharacterRank>> GetFactionCharacterRanksAsync(Guid playerId, string characterName, CancellationToken cancel = default); // #Cythisiax Added - faction rank
        Task UpsertFactionCharacterRankAsync(FactionCharacterRank data); // #Cythisiax Added - faction rank
        Task<FactionCharacterKit?> GetFactionCharacterKitAsync(Guid playerId, string characterName, string job, CancellationToken cancel = default); // #Cythisiax Added - custom loadout kit
        Task UpsertFactionCharacterKitAsync(FactionCharacterKit data); // #Cythisiax Added - custom loadout kit
        Task<List<AtmPlacement>> GetAllAtmPlacementsAsync(CancellationToken cancel = default);
        Task UpsertAtmPlacementAsync(AtmPlacement placement);
        Task RemoveAtmPlacementAsync(string placementKey);
        // #Cythisiax Added - F14 persistent player data
        Task<CharacterPlayerData?> GetCharacterPlayerDataAsync(Guid playerId, string characterName, CancellationToken cancel = default);
        Task<F14ProfileScale?> GetProfileScaleAsync(NetUserId userId, int slot); // #Cythisiax Added - height and weight sliders
        Task<bool> SetProfileScaleAsync(NetUserId userId, int slot, string name, float height, float width); // #Cythisiax Added
        Task UpsertCharacterPlayerDataAsync(CharacterPlayerData data);
        // #Cythisiax Added - F14 persistent spawn: admin-placed entities, tiles and decals
        Task<List<PersistentEntity>> GetAllPersistentEntitiesAsync(CancellationToken cancel = default);
        Task UpsertPersistentEntityAsync(PersistentEntity entity);
        Task RemovePersistentEntityAsync(string persistenceId);
        Task<List<PersistentTile>> GetAllPersistentTilesAsync(CancellationToken cancel = default);
        Task UpsertPersistentTileAsync(PersistentTile tile);
        Task RemovePersistentTileAsync(string persistenceId);
        Task RemovePersistentTilesAsync(IEnumerable<string> persistenceIds);
        Task<List<PersistentDecal>> GetAllPersistentDecalsAsync(CancellationToken cancel = default);
        Task UpsertPersistentDecalAsync(PersistentDecal decal);
        Task RemovePersistentDecalsAsync(IEnumerable<string> persistenceIds);
        Task AddMarketSaleAsync(MarketSale sale);
        Task<List<MarketSale>> GetRecentMarketSalesAsync(int days = 14, CancellationToken cancel = default);
        // #Cythisiax Added - F14 Discord link for existing player accounts (ported from fork)
        Task<string?> GetPlayerDiscordIdAsync(NetUserId userId, CancellationToken cancel = default);
        Task SetPlayerDiscordIdAsync(NetUserId userId, string discordId);
        Task<NetUserId?> GetUserIdByDiscordIdAsync(string discordId, CancellationToken cancel = default);

        // #Cythisiax Added - ahelp ticket audit log
        Task AddHelpTicketEventAsync(HelpTicketEvent ticketEvent);

        Task<(List<HelpTicketEvent> Events, int TotalCount)> GetHelpTicketEventsAsync(
            Guid? playerId = null,
            int limit = 100,
            int offset = 0,
            string? playerName = null,
            string? adminName = null,
            Guid? adminId = null,
            DateTime? startDate = null,
            DateTime? endDate = null,
            CancellationToken cancel = default);

        Task<(List<AdminStatEntry> Stats, TicketPeriodSummary Summary)> GetAdminStatisticsAsync(
            DateTime? startDate = null,
            DateTime? endDate = null,
            CancellationToken cancel = default);
    }

    // #Cythisiax Added - Faction roster: one (player, job whitelist) row with the player's last seen username.
    public sealed record JobWhitelistHolder(Guid UserId, string UserName, string RoleId);

    public sealed partial class ServerDbManager
    {
        // #Cythisiax Added - fork personal bunkers
        public Task<int?> GetBunkerProfileIdAsync(NetUserId userId, int slot, string name)
        {
            return RunDbCommand(() => _db.GetBunkerProfileIdAsync(userId, slot, name));
        }

        // #Cythisiax Added - F14 currency and market sale persistence (ported from fork ServerDbManager.cs)
        public Task<CharacterCurrency?> GetCharacterCurrencyAsync(Guid playerId, string characterName, CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetCharacterCurrencyAsync(playerId, characterName, cancel));
        }

        public Task UpsertCharacterCurrencyAsync(Guid playerId, string characterName, int bottlecaps, int ncrDollars = 0, int silver = 0, int gold = 0, int legionDenarii = 0, int prewarMoney = 0)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertCharacterCurrencyAsync(playerId, characterName, bottlecaps, ncrDollars, silver, gold, legionDenarii, prewarMoney));
        }

        public Task AddMarketSaleAsync(MarketSale sale)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.AddMarketSaleAsync(sale));
        }

        public Task<List<MarketSale>> GetRecentMarketSalesAsync(int days = 14, CancellationToken cancel = default)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetRecentMarketSalesAsync(days, cancel));
        }

        // #Cythisiax Added - F14 faction rank and ATM placement persistence (ported from fork)
        public Task<List<FactionCharacterRank>> GetFactionCharacterRanksAsync(Guid playerId, string characterName, CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetFactionCharacterRanksAsync(playerId, characterName, cancel));
        }

        public Task UpsertFactionCharacterRankAsync(FactionCharacterRank data)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertFactionCharacterRankAsync(data));
        }

        // #Cythisiax Added - F14 Discord link for existing player accounts (ported from fork)
        public Task<string?> GetPlayerDiscordIdAsync(NetUserId userId, CancellationToken cancel = default)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetPlayerDiscordIdAsync(userId, cancel));
        }

        public Task SetPlayerDiscordIdAsync(NetUserId userId, string discordId)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.SetPlayerDiscordIdAsync(userId, discordId));
        }

        public Task<NetUserId?> GetUserIdByDiscordIdAsync(string discordId, CancellationToken cancel = default)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetUserIdByDiscordIdAsync(discordId, cancel));
        }

        // #Cythisiax Added - custom loadout kit
        public Task<FactionCharacterKit?> GetFactionCharacterKitAsync(Guid playerId, string characterName, string job, CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetFactionCharacterKitAsync(playerId, characterName, job, cancel));
        }

        public Task UpsertFactionCharacterKitAsync(FactionCharacterKit data)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertFactionCharacterKitAsync(data));
        }

        public Task<List<AtmPlacement>> GetAllAtmPlacementsAsync(CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetAllAtmPlacementsAsync(cancel));
        }

        public Task UpsertAtmPlacementAsync(AtmPlacement placement)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertAtmPlacementAsync(placement));
        }

        public Task RemoveAtmPlacementAsync(string placementKey)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.RemoveAtmPlacementAsync(placementKey));
        }

        // #Cythisiax Added - F14 persistent player data (ported from fork ServerDbManager.cs)
        // #Cythisiax Added - height and weight sliders
        public Task<F14ProfileScale?> GetProfileScaleAsync(NetUserId userId, int slot)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetProfileScaleAsync(userId, slot));
        }

        public Task<bool> SetProfileScaleAsync(NetUserId userId, int slot, string name, float height, float width)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.SetProfileScaleAsync(userId, slot, name, height, width));
        }

        public Task<CharacterPlayerData?> GetCharacterPlayerDataAsync(Guid playerId, string characterName, CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetCharacterPlayerDataAsync(playerId, characterName, cancel));
        }

        public Task UpsertCharacterPlayerDataAsync(CharacterPlayerData data)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertCharacterPlayerDataAsync(data));
        }

        // #Cythisiax Added - F14 persistent spawn: admin-placed entities, tiles and decals (ported from fork ServerDbManager.cs)
        public Task<List<PersistentEntity>> GetAllPersistentEntitiesAsync(CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetAllPersistentEntitiesAsync(cancel));
        }

        public Task UpsertPersistentEntityAsync(PersistentEntity entity)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertPersistentEntityAsync(entity));
        }

        public Task RemovePersistentEntityAsync(string persistenceId)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.RemovePersistentEntityAsync(persistenceId));
        }

        public Task<List<PersistentTile>> GetAllPersistentTilesAsync(CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetAllPersistentTilesAsync(cancel));
        }

        public Task UpsertPersistentTileAsync(PersistentTile tile)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertPersistentTileAsync(tile));
        }

        public Task RemovePersistentTileAsync(string persistenceId)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.RemovePersistentTileAsync(persistenceId));
        }

        public Task RemovePersistentTilesAsync(IEnumerable<string> persistenceIds)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.RemovePersistentTilesAsync(persistenceIds));
        }

        public Task<List<PersistentDecal>> GetAllPersistentDecalsAsync(CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetAllPersistentDecalsAsync(cancel));
        }

        public Task UpsertPersistentDecalAsync(PersistentDecal decal)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.UpsertPersistentDecalAsync(decal));
        }

        public Task RemovePersistentDecalsAsync(IEnumerable<string> persistenceIds)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.RemovePersistentDecalsAsync(persistenceIds));
        }

        // #Cythisiax Added - Faction roster: all holders of any of the given job whitelists.
        public Task<List<JobWhitelistHolder>> GetJobWhitelistHolders(
            IReadOnlyCollection<string> roles,
            CancellationToken cancel = default)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetJobWhitelistHolders(roles, cancel));
        }

        // #Cythisiax Added - ahelp ticket audit log
        public Task AddHelpTicketEventAsync(HelpTicketEvent ticketEvent)
        {
            DbWriteOpsMetric.Inc();
            return RunDbCommand(() => _db.AddHelpTicketEventAsync(ticketEvent));
        }

        public Task<(List<HelpTicketEvent> Events, int TotalCount)> GetHelpTicketEventsAsync(
            Guid? playerId,
            int limit,
            int offset,
            string? playerName,
            string? adminName,
            Guid? adminId,
            DateTime? startDate,
            DateTime? endDate,
            CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetHelpTicketEventsAsync(
                playerId, limit, offset, playerName, adminName, adminId, startDate, endDate, cancel));
        }

        public Task<(List<AdminStatEntry> Stats, TicketPeriodSummary Summary)> GetAdminStatisticsAsync(
            DateTime? startDate,
            DateTime? endDate,
            CancellationToken cancel)
        {
            DbReadOpsMetric.Inc();
            return RunDbCommand(() => _db.GetAdminStatisticsAsync(startDate, endDate, cancel));
        }
    }
}
