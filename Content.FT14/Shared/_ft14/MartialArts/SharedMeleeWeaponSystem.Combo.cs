using Content.Shared._ft14.MartialArts;
using Robust.Shared.Player;

namespace Content.Shared.Weapons.Melee;

public abstract partial class SharedMeleeWeaponSystem
{
    /// <summary>
    /// Feeds a melee input into the martial arts combo engine.
    /// </summary>
    // #Cythisiax Fixed - the target must be in reach, single input combos like the foot sweep worked from across the screen (issue 226)
    private void RaiseComboInput(
        EntityUid user,
        EntityUid? target,
        EntityUid weaponUid,
        MeleeWeaponComponent weapon,
        MisfitsComboAttackType type,
        ICommonSession? session)
    {
        if (target is not { } victim ||
            TerminatingOrDeleted(victim) ||
            !HasComp<CanPerformComboComponent>(user) ||
            !InRange(user, victim, weapon.Range, session))
        {
            return;
        }

        RaiseLocalEvent(user, new MisfitsComboAttackPerformedEvent(user, victim, weaponUid, type));
    }
}
