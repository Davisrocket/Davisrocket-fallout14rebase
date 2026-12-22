// #Cythisiax Added - fork port: awaitable whitelist writes for the Discord rep sync (DiscordRoleSyncManager).
// Wizden's AddWhitelist and RemoveWhitelist are async void, so the sync couldn't tell if the write went through
// before writing it down.
using System.Threading.Tasks;
using Content.Shared.Roles;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server.Players.JobWhitelist;

public sealed partial class JobWhitelistManager
{
    /// <summary>
    /// Same as <see cref="AddWhitelist"/>, but waits for the database write.
    /// </summary>
    public async Task AddWhitelistAsync(NetUserId player, ProtoId<JobPrototype> job)
    {
        await _db.AddJobWhitelist(player, job);
        _whitelists.GetValueOrDefault(player)?.Add(job);

        if (_player.TryGetSessionById(player, out var session))
            SendJobWhitelist(session);
    }

    /// <summary>
    /// Same as <see cref="RemoveWhitelist"/>, but waits for the database write.
    /// </summary>
    public async Task RemoveWhitelistAsync(NetUserId player, ProtoId<JobPrototype> job)
    {
        await _db.RemoveJobWhitelist(player, job);
        _whitelists.GetValueOrDefault(player)?.Remove(job);

        if (_player.TryGetSessionById(player, out var session))
            SendJobWhitelist(session);
    }
}
