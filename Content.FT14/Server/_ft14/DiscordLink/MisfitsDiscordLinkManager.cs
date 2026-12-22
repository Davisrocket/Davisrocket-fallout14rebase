// #Cythisiax Added - fork port (Fallout14 Discord link, server side).
// The player presses Link Discord in the lobby and the game hands them a short code. They type /link CODE in the
// Fallout14 Discord, and Codsworth passes it back here through the server API (ServerApi.DiscordLink.cs).
// Codsworth also sends the player's Discord roles, which set admin ranks and rep whitelists (DiscordRoleSyncManager).
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Shared._ft14.DiscordLink;
using Content.Shared.CCVar;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._ft14.DiscordLink;

public sealed partial class MisfitsDiscordLinkManager
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IServerNetManager _net = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private DiscordRoleSyncManager _roleSync = default!;

    // no 0 O 1 I so codes are easy to read and type
    private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 6;

    private ISawmill _sawmill = default!;

    // who has a linked Discord, filled in when they join so job checks don't need the database
    private readonly HashSet<NetUserId> _linked = new();

    // codes waiting for Codsworth, code to player and when it runs out
    private readonly Dictionary<string, (NetUserId User, TimeSpan Expires)> _codes = new();

    // wrong code tries per Discord account, so nobody can just guess codes over and over
    private readonly Dictionary<string, (int Count, TimeSpan Since)> _badTries = new();
    private const int MaxBadTries = 5;
    private static readonly TimeSpan BadTryWindow = TimeSpan.FromMinutes(10);

    /// <summary>Fires on the main thread when a player finishes linking.</summary>
    public event Action<NetUserId>? Linked;

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("ft14.discordLink");

        // The fork also synced Patreon supporter perks from Discord roles here. The supporter system was dropped in the Wizden port.

        _net.RegisterNetMessage<MsgMisfitsDiscordLinkStatusRequest>(OnStatusRequest);
        _net.RegisterNetMessage<MsgMisfitsDiscordLinkBegin>(OnBegin);
        _net.RegisterNetMessage<MsgMisfitsDiscordLinkCheck>(OnStatusCheck);
        _net.RegisterNetMessage<MsgMisfitsDiscordLinkStatus>();

        _player.PlayerStatusChanged += OnPlayerStatusChanged;
        _roleSync.Initialize();
    }

    /// <summary>True when this player has a Discord account linked. Only known for players who joined this round.</summary>
    public bool IsLinked(NetUserId userId)
    {
        return _linked.Contains(userId);
    }

    // #Cythisiax Fixed - per-player cooldown on the client net messages
    private readonly Dictionary<NetUserId, TimeSpan> _lastMsg = new();
    private static readonly TimeSpan MsgCooldown = TimeSpan.FromSeconds(2);

    private bool OnCooldown(NetUserId userId)
    {
        var now = _timing.RealTime;
        if (_lastMsg.TryGetValue(userId, out var last) && now - last < MsgCooldown)
            return true;
        _lastMsg[userId] = now;
        return false;
    }

    private void OnStatusRequest(MsgMisfitsDiscordLinkStatusRequest msg)
    {
        if (OnCooldown(msg.MsgChannel.UserId))
            return;

        Send(msg.MsgChannel.UserId, IsLinked(msg.MsgChannel.UserId));
    }

    private void OnStatusCheck(MsgMisfitsDiscordLinkCheck msg)
    {
        if (OnCooldown(msg.MsgChannel.UserId))
            return;

        Send(msg.MsgChannel.UserId, IsLinked(msg.MsgChannel.UserId));
    }

    // the player pressed Link Discord, hand them a code
    private void OnBegin(MsgMisfitsDiscordLinkBegin msg)
    {
        var userId = msg.MsgChannel.UserId;
        if (OnCooldown(userId))
            return;

        if (IsLinked(userId))
        {
            Send(userId, linked: true);
            return;
        }

        var code = MakeCode(userId);
        Send(userId, linked: false, link: code);

        if (_player.TryGetSessionById(userId, out var session))
            _chat.DispatchServerMessage(session, Loc.GetString("discord-link-code-message", ("code", code), ("invite", InviteText())));
    }

    private string MakeCode(NetUserId userId)
    {
        var now = _timing.RealTime;

        // throw out old codes, and any earlier code this player had
        foreach (var (oldCode, entry) in _codes.ToList())
        {
            if (entry.Expires <= now || entry.User == userId)
                _codes.Remove(oldCode);
        }

        string code;
        do
        {
            code = new string(Enumerable.Range(0, CodeLength)
                .Select(_ => CodeLetters[RandomNumberGenerator.GetInt32(CodeLetters.Length)])
                .ToArray());
        } while (_codes.ContainsKey(code));

        var minutes = Math.Max(1, _cfg.GetCVar(CCVars.MisfitsDiscordLinkCodeMinutes));
        _codes[code] = (userId, now + TimeSpan.FromMinutes(minutes));
        return code;
    }

    /// <summary>
    /// Codsworth sends a code someone typed in the Discord. Run on the main thread.
    /// Gives back the linked player's name, or an error the bot can show them.
    /// </summary>
    public async Task<(bool Ok, string Message, NetUserId? UserId)> TryRedeemCode(string code, string discordId, IReadOnlyCollection<string> roles)
    {
        var now = _timing.RealTime;

        // forget old wrong tries so the list doesn't keep growing
        foreach (var (oldId, old) in _badTries.ToList())
        {
            if (now - old.Since > BadTryWindow)
                _badTries.Remove(oldId);
        }

        // too many wrong codes from this Discord account lately, make them wait
        if (_badTries.TryGetValue(discordId, out var tries))
        {
            if (now - tries.Since > BadTryWindow)
                _badTries.Remove(discordId);
            else if (tries.Count >= MaxBadTries)
                return (false, "Too many wrong codes. Wait a few minutes and try again.", null);
        }

        code = code.Trim().ToUpperInvariant();
        if (!_codes.TryGetValue(code, out var entry) || entry.Expires <= now)
        {
            _codes.Remove(code);
            var bad = _badTries.TryGetValue(discordId, out var seen) ? seen : (Count: 0, Since: now);
            _badTries[discordId] = (bad.Count + 1, bad.Since);
            return (false, "That code is wrong or ran out. Press Link Discord in the game lobby for a new one.", null);
        }

        // take the code out before waiting on the database, so the same code can't be used twice at once
        _codes.Remove(code);

        var userId = entry.User;
        try
        {
            // a game account already linked to a different Discord can't quietly move over,
            // or the old Discord's rank would stay stuck on this account. Staff unlink it first
            var current = await _db.GetPlayerDiscordIdAsync(userId);
            if (!string.IsNullOrWhiteSpace(current) && current != discordId)
            {
                _codes[code] = entry; // give the code back, it's still good once staff unlink the old one
                return (false, "That game account is already linked to a different Discord. Ask staff to unlink it first.", null);
            }

            await _db.SetPlayerDiscordIdAsync(userId, discordId);
        }
        catch (InvalidOperationException)
        {
            return (false, "That Discord account is already linked to another game account. Ask staff if this is wrong.", null);
        }
        catch
        {
            // something else went wrong, give the code back so they can try again
            _codes[code] = entry;
            throw;
        }

        _badTries.Remove(discordId);
        _linked.Add(userId);

        var name = await NameOf(userId);
        _sawmill.Info($"Linked Discord {discordId} to {name} ({userId}).");

        // their Discord staff or rep role sets their admin rank right away, that also reloads their powers
        var (_, rankChanged) = await _roleSync.SyncAsync(userId, roles);

        if (_player.TryGetSessionById(userId, out var session))
        {
            Send(userId, linked: true);
            _chat.DispatchServerMessage(session, Loc.GetString("discord-link-done-message"));

            // admins waiting on a link get their powers now, unless the role sync already reloaded them
            if (!rankChanged)
                IoCManager.Resolve<IAdminManager>().ReloadAdmin(session);
        }

        Linked?.Invoke(userId);
        return (true, name, userId);
    }

    /// <summary>
    /// Codsworth sends a linked member's Discord roles whenever they change, so admin ranks and rep whitelists stay right.
    /// Null when that Discord account isn't linked to anyone, false when the rank sync failed.
    /// </summary>
    public async Task<bool?> SyncRolesForDiscord(string discordId, IReadOnlyCollection<string> roles)
    {
        if (await _db.GetUserIdByDiscordIdAsync(discordId) is not { } userId)
            return null;

        var (ok, _) = await _roleSync.SyncAsync(userId, roles);
        return ok;
    }

    private async void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        try
        {
            if (args.NewStatus == SessionStatus.Disconnected)
            {
                _linked.Remove(args.Session.UserId);
                _lastMsg.Remove(args.Session.UserId); // #Cythisiax Added
                return;
            }

            if (args.NewStatus == SessionStatus.Connected)
            {
                await LoadLink(args.Session);
                Send(args.Session.UserId, IsLinked(args.Session.UserId));
                return;
            }

            // a gentle reminder once they're in the lobby, until they link
            if (args.NewStatus == SessionStatus.InGame
                && _cfg.GetCVar(CCVars.MisfitsDiscordLinkEnabled)
                && !IsLinked(args.Session.UserId))
            {
                // a player can get here before the load above has answered, so ask again before nagging
                await LoadLink(args.Session);
                if (args.Session.Status != SessionStatus.InGame)
                    return;

                if (IsLinked(args.Session.UserId))
                {
                    Send(args.Session.UserId, linked: true);
                    return;
                }

                _chat.DispatchServerMessage(args.Session, Loc.GetString("discord-link-reminder-message", ("invite", InviteText())));
            }
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Failed to load Discord link for {args.Session.Name} ({args.Session.UserId}): {ex}");
        }
    }

    private async Task LoadLink(ICommonSession session)
    {
        var discordId = await _db.GetPlayerDiscordIdAsync(session.UserId);
        // skip it if they already left while the database was answering
        if (!string.IsNullOrWhiteSpace(discordId) && session.Status != SessionStatus.Disconnected)
            _linked.Add(session.UserId);
    }

    private string InviteText()
    {
        var invite = _cfg.GetCVar(CCVars.MisfitsDiscordLinkInvite).Trim();
        return string.IsNullOrEmpty(invite) ? string.Empty : $" ({invite})";
    }

    private async Task<string> NameOf(NetUserId userId)
    {
        if (_player.TryGetSessionById(userId, out var session))
            return session.Name;

        var record = await _db.GetPlayerRecordByUserId(userId);
        return record?.LastSeenUserName ?? userId.ToString();
    }

    private void Send(NetUserId userId, bool linked, string link = "", string error = "")
    {
        if (!_player.TryGetSessionById(userId, out var session))
            return;

        _net.ServerSendMessage(new MsgMisfitsDiscordLinkStatus
        {
            IsLinked = linked,
            Link = link,
            Error = error,
        }, session.Channel);
    }
}
