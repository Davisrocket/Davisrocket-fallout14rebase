// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Input;
using Content.Shared._ft14.Medical.Targeting;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;

namespace Content.Client._ft14.Medical.Targeting;

/// <summary>
/// Picks zones for the local player and tells the HUD when the zone, the limbs or the controlled body change.
/// </summary>
public sealed partial class F14TargetingClientSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IPlayerManager _player = default!;

    /// <summary>Something the HUD draws may have changed.</summary>
    public event Action? Changed;

    /// <summary>Whether limb damage is switched on.</summary>
    public bool Enabled { get; private set; } = true;

    // Raised on the next frame: by then a detach, a removal or a prediction replay has finished.
    private bool _dirty;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<F14TargetingComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<F14TargetingComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<F14TargetingComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<F14TargetingComponent, LocalPlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<F14TargetingComponent, LocalPlayerDetachedEvent>(OnDetached);

        Subs.CVar(_config, F14TargetingCVars.LimbDamageEnabled, OnToggled, true);

        var binds = CommandBinds.Builder;
        Bind(binds, F14TargetingKeyFunctions.TargetHead, F14TargetZone.Head);
        Bind(binds, F14TargetingKeyFunctions.TargetTorso, F14TargetZone.Torso);
        Bind(binds, F14TargetingKeyFunctions.TargetLeftArm, F14TargetZone.ArmLeft);
        Bind(binds, F14TargetingKeyFunctions.TargetLeftHand, F14TargetZone.HandLeft);
        Bind(binds, F14TargetingKeyFunctions.TargetRightArm, F14TargetZone.ArmRight);
        Bind(binds, F14TargetingKeyFunctions.TargetRightHand, F14TargetZone.HandRight);
        Bind(binds, F14TargetingKeyFunctions.TargetLeftLeg, F14TargetZone.LegLeft);
        Bind(binds, F14TargetingKeyFunctions.TargetLeftFoot, F14TargetZone.FootLeft);
        Bind(binds, F14TargetingKeyFunctions.TargetRightLeg, F14TargetZone.LegRight);
        Bind(binds, F14TargetingKeyFunctions.TargetRightFoot, F14TargetZone.FootRight);
        binds.Register<F14TargetingClientSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<F14TargetingClientSystem>();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!_dirty)
            return;

        _dirty = false;
        Changed?.Invoke();
    }

    /// <summary>The local player's targeting, null when nothing should be shown.</summary>
    public F14TargetingComponent? GetLocalTargeting()
    {
        if (!Enabled
            || _player.LocalEntity is not { } user
            || !TryComp<F14TargetingComponent>(user, out var targeting)
            || targeting.LifeStage > ComponentLifeStage.Running)
        {
            return null;
        }

        return targeting;
    }

    /// <summary>Aims the local player at a zone.</summary>
    public void SelectZone(F14TargetZone zone)
    {
        if (GetLocalTargeting() is not { } targeting
            || targeting.Zone == zone
            || _player.LocalEntity is not { } user)
        {
            return;
        }

        RaisePredictiveEvent(new F14SelectTargetZoneEvent(zone));
        _dirty = true;
    }

    private void Bind(CommandBinds.BindingsBuilder binds, BoundKeyFunction key, F14TargetZone zone)
    {
        binds.Bind(key, InputCmdHandler.FromDelegate(_ => SelectZone(zone), handle: false));
    }

    private void OnStartup(Entity<F14TargetingComponent> ent, ref ComponentStartup args)
    {
        MarkIfLocal(ent);
    }

    private void OnShutdown(Entity<F14TargetingComponent> ent, ref ComponentShutdown args)
    {
        MarkIfLocal(ent);
    }

    private void OnState(Entity<F14TargetingComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        MarkIfLocal(ent);
    }

    private void OnAttached(Entity<F14TargetingComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        _dirty = true;
    }

    private void OnDetached(Entity<F14TargetingComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        _dirty = true;
    }

    private void OnToggled(bool enabled)
    {
        Enabled = enabled;
        _dirty = true;
    }

    private void MarkIfLocal(EntityUid uid)
    {
        if (_player.LocalEntity == uid)
            _dirty = true;
    }
}
