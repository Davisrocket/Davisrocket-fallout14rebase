using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Mobs;

/// <summary>
/// Mobs with this can still drag themselves along while critical, very slowly, as in the old fork.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class F14CritCrawlComponent : Component
{
    /// <summary>
    /// Share of normal speed left while critical.
    /// </summary>
    [DataField]
    public float SpeedModifier = 0.05f;
}

public sealed partial class F14CritCrawlSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<F14CritCrawlComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<F14CritCrawlComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    private void OnMobStateChanged(Entity<F14CritCrawlComponent> ent, ref MobStateChangedEvent args)
    {
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnRefreshSpeed(Entity<F14CritCrawlComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!TryComp<MobStateComponent>(ent, out var mobState) || mobState.CurrentState != MobState.Critical)
            return;

        var modifier = ent.Comp.SpeedModifier;

        // Knockdown already slows the mob, do not stack the two.
        if (TryComp<KnockedDownComponent>(ent, out var knocked) && knocked.SpeedModifier > 0f)
            modifier /= knocked.SpeedModifier;

        args.ModifySpeed(modifier);
    }
}
