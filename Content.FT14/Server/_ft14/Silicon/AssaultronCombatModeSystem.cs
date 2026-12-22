using Content.Server._ft14.CombatMode;
using Content.Shared._ft14.Silicon;
using Content.Shared.CombatMode;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;

namespace Content.Server._ft14.Silicon;

/// <summary>
/// Drops an Assaultron back out of combat mode if it is holding a melee weapon.
/// </summary>
public sealed partial class AssaultronCombatModeSystem : EntitySystem
{
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AssaultronMeleeWeaponBlockerComponent, CombatModeActivatedEvent>(OnCombatModeActivated);
    }

    private void OnCombatModeActivated(Entity<AssaultronMeleeWeaponBlockerComponent> ent, ref CombatModeActivatedEvent args)
    {
        if (!_hands.TryGetActiveItem(ent.Owner, out var held) || !HasComp<MeleeWeaponComponent>(held))
            return;

        _combat.SetInCombatMode(ent, false);
        _popup.PopupEntity(ent.Comp.Popup, ent, ent);
    }
}
