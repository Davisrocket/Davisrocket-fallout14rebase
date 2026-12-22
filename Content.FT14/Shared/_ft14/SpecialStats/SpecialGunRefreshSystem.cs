using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared.Hands;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._ft14.SpecialStats;

/// <summary>
/// Refreshes held gun modifiers when holder-based SPECIAL effects can change.
/// </summary>
public sealed partial class SpecialGunRefreshSystem : EntitySystem
{
    [Dependency] private SharedGunSystem _gun = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpecialChangedEvent>(OnSpecialChanged);
        SubscribeLocalEvent<SpecialStatsReadyEvent>(OnStatsReady);
        SubscribeLocalEvent<GunComponent, GotEquippedHandEvent>(OnGunEquipped);
        SubscribeLocalEvent<GunComponent, GotUnequippedHandEvent>(OnGunUnequipped);
    }

    private void OnSpecialChanged(ref SpecialChangedEvent args)
    {
        RefreshActiveGun(args.ChangedEntity);
    }

    private void OnStatsReady(ref SpecialStatsReadyEvent args)
    {
        RefreshActiveGun(args.Entity);
    }

    private void OnGunEquipped(Entity<GunComponent> ent, ref GotEquippedHandEvent args)
    {
        _gun.RefreshModifiers((ent.Owner, ent.Comp));
    }

    private void OnGunUnequipped(Entity<GunComponent> ent, ref GotUnequippedHandEvent args)
    {
        _gun.RefreshModifiers((ent.Owner, ent.Comp));
    }

    private void RefreshActiveGun(EntityUid user)
    {
        if (_gun.TryGetGun(user, out var gun)) // #Cythisiax Edited - Wizden TryGetGun(out Entity<GunComponent>)
            _gun.RefreshModifiers(gun.AsNullable());
    }
}
