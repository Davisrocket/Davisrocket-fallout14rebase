// #Cythisiax Added - ported from the fork's edits to Wizden Content.Client/Silicons/StationAi/StationAiSystem.cs: the command
// overlay lifecycle follows the local player's StationAiNpcCommander component (core brain or shunted body). Own system
// here so the Wizden client StationAiSystem needs no edit.
using Content.Shared._ft14.Silicon;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client._ft14.Silicon;

public sealed partial class StationAiNpcCommandOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayMgr = default!;
    [Dependency] private IPlayerManager _player = default!;

    private StationAiNpcCommandOverlay? _commandOverlay;

    public override void Initialize()
    {
        base.Initialize();

        // [Changed by MisfitsCrew/Operator] Bind command feedback to the commander component so it follows shunted control.
        SubscribeLocalEvent<StationAiNpcCommanderComponent, LocalPlayerAttachedEvent>(OnCommanderAttached);
        SubscribeLocalEvent<StationAiNpcCommanderComponent, LocalPlayerDetachedEvent>(OnCommanderDetached);
        SubscribeLocalEvent<StationAiNpcCommanderComponent, ComponentInit>(OnCommanderInit);
        SubscribeLocalEvent<StationAiNpcCommanderComponent, ComponentRemove>(OnCommanderRemove);
    }

    // [Changed by MisfitsCrew/Operator] Section: command-overlay lifecycle follows local control between core and shunted body.
    private void OnCommanderAttached(Entity<StationAiNpcCommanderComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        AddCommandOverlay();
    }

    private void OnCommanderDetached(Entity<StationAiNpcCommanderComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        RemoveCommandOverlay();
    }

    private void OnCommanderInit(Entity<StationAiNpcCommanderComponent> ent, ref ComponentInit args)
    {
        if (_player.LocalEntity == ent.Owner)
            AddCommandOverlay();
    }

    private void OnCommanderRemove(Entity<StationAiNpcCommanderComponent> ent, ref ComponentRemove args)
    {
        if (_player.LocalEntity == ent.Owner)
            RemoveCommandOverlay();
    }

    private void AddCommandOverlay()
    {
        if (_commandOverlay != null)
            return;

        _commandOverlay = new StationAiNpcCommandOverlay();
        _overlayMgr.AddOverlay(_commandOverlay);
    }

    private void RemoveCommandOverlay()
    {
        if (_commandOverlay == null)
            return;

        _overlayMgr.RemoveOverlay(_commandOverlay);
        _commandOverlay = null;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        // [Changed by MisfitsCrew/Operator] Ensure command feedback cannot survive client system shutdown.
        RemoveCommandOverlay();
    }
}
