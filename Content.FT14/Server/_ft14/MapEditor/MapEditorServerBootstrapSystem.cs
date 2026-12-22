// #Misfits Change /Add/ Offline map editor server bootstrap.
// Promotes the local host into mapping permissions when the dedicated launcher enables the
// mapeditor cvar, so the editor can immediately load into mapping mode after connect.
using Content.Server.Administration.Managers;
using Content.Shared._ft14.CCVar;
using System.Net;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Player;

namespace Content.Server._ft14.MapEditor; // #Cythisiax Edited - fork namespace Content.Server.MapEditor moved into _ft14

public sealed partial class MapEditorServerBootstrapSystem : EntitySystem
{
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IConfigurationManager _configuration = default!;

    private bool _enabled;
    private bool _promoted;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_configuration, MapEditorCVars.Enabled, enabled => _enabled = enabled, true);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
    }

    private void OnPlayerAttached(PlayerAttachedEvent ev)
    {
        if (!_enabled || _promoted)
            return;

        // #Cythisiax Fixed - only promote a local (loopback) connection to host, so a live server with the cvar set by mistake never hands host to the first remote player
        if (!IPAddress.IsLoopback(ev.Player.Channel.RemoteEndPoint.Address))
            return;

        _adminManager.PromoteHost(ev.Player);
        _promoted = true;
    }
}