// #Cythisiax Added - JobSpecial for EE TraitModifyUnarmed: tweaks the character's innate melee (unarmed) attack.
// Not ported: heavyOnLightMiss and maxTargets, the port's melee has no per-weapon equivalent for them.
using Content.Shared.Roles;
using Content.Shared.Damage;
using Content.Shared.Weapons.Melee;
using JetBrains.Annotations;
using Robust.Shared.Audio;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Server.Jobs;

[UsedImplicitly]
public sealed partial class TraitModifyUnarmed : JobSpecial
{
    /// <summary>
    /// The sound played on hitting targets.
    /// </summary>
    [DataField]
    public SoundSpecifier? SoundHit;

    /// <summary>
    /// The animation to play on hit.
    /// </summary>
    [DataField]
    public EntProtoId? Animation;

    /// <summary>
    /// Whether the wide (sweep) animation is the same as the light attack animation.
    /// </summary>
    [DataField]
    public bool HeavyAnimationFromLight = true;

    /// <summary>
    /// The damage values of unarmed damage.
    /// </summary>
    [DataField]
    public DamageSpecifier? Damage;

    /// <summary>
    /// Additional damage added to the existing damage.
    /// </summary>
    [DataField]
    public DamageSpecifier? FlatDamageIncrease;

    /// <summary>
    /// What to multiply the melee range by.
    /// </summary>
    [DataField]
    public float? RangeModifier;

    /// <summary>
    /// What to multiply the attack rate by.
    /// </summary>
    [DataField]
    public float? AttackRateModifier;

    /// <summary>
    /// How wide the swing is, in degrees.
    /// </summary>
    [DataField]
    public float? SwingAngle;

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        if (!entMan.TryGetComponent<MeleeWeaponComponent>(mob, out var melee))
            return;

        if (SoundHit != null)
            melee.HitSound = SoundHit;

        if (Animation != null)
        {
            melee.Animation = Animation.Value;
            if (HeavyAnimationFromLight)
                melee.WideAnimation = melee.Animation;
        }

        if (Damage != null)
            melee.Damage = Damage;

        if (FlatDamageIncrease != null)
            melee.Damage += FlatDamageIncrease;

        if (RangeModifier != null)
            melee.Range *= RangeModifier.Value;

        if (AttackRateModifier != null)
            melee.AttackRate /= AttackRateModifier.Value; // #Cythisiax Fixed - the modifier scales the fork's attack delay, Wizden's value is a rate

        if (SwingAngle != null)
            melee.Angle = Angle.FromDegrees(SwingAngle.Value);

        entMan.Dirty(mob, melee);
    }
}
