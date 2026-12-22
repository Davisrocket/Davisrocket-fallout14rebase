// #Misfits Change
// #Cythisiax Edited - ported from fork: Wizden humanoid API (HumanoidProfileComponent.Species), single DamageModifierSetId slot, popups replace private chat messages; species swap left out (no Wizden SetSpecies, see TODO); gamma shield dropped (single modifier set slot)

using Content.Shared.Damage.Components; // #Cythisiax Added - Wizden namespace
using Content.Server._ft14.Ghoul;
using Content.Server.Chat.Systems;
using Content.Server.Polymorph.Systems;
using Content.Shared._ft14.Radiation.Components;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Random;


namespace Content.Server._ft14.GhoulReversal;

/// <summary>
/// When a humanoid with GhoulifyOnRadiationDeathComponent dies to radiation damage,
/// they transform into the Ghoul player species and are revived at low health,
/// instead of fully dying. The Promethine chemistry reagent can reverse this
/// within the first 12 real hours.
/// </summary>
public sealed partial class GhoulifyOnRadiationDeathSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PolymorphSystem _polymorph = default!; // #Cythisiax Added - species swap by polymorph


    private const int FallbackCritThreshold = 100;

    /// <summary>
    /// Damage modifier set id (Content.FT14/Resources/Prototypes/_ft14/Damage/modifier_sets_n14.yml).
    /// </summary>
    private const string GhoulDamageSet = "Ghoul";

    private const string RadiationGhoulPolymorph = "RadiationGhoulPolymorph"; // #Cythisiax Added

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GhoulifyOnRadiationDeathComponent, MobStateChangedEvent>(OnMobStateDeath);
    }

    private void OnMobStateDeath(EntityUid uid, GhoulifyOnRadiationDeathComponent component, MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        // Must be a humanoid player character
        if (!TryComp<HumanoidProfileComponent>(uid, out var appearance))
            return;

        // Don't re-ghoulify someone already a ghoul or super mutant
        if (appearance.Species.Id == "Ghoul" || appearance.Species.Id == "GhoulGlowing" || appearance.Species.Id == "SuperMutant")
            return;

        // Check that a meaningful amount of radiation damage was accumulated
        if (!TryComp<DamageableComponent>(uid, out var damageable))
            return;

        var radDamage = 0f;
        if (_damageable.GetAllDamage((uid, damageable)).DamageDict.TryGetValue("Radiation", out var rad)) // #Cythisiax Edited - Damage is DamageableSystem-only
            radDamage = rad.Float();

        if (radDamage < component.MinimumRadiationDamage)
            return;

        // --- Transform into Ghoul player species ---
        // #Cythisiax Fixed - Wizden has no runtime species swap, so the body is polymorphed into the ghoul player mob
        // (keeps name, inventory, mind and the human look) and everything below runs on the new body.
        if (_polymorph.PolymorphEntity(uid, RadiationGhoulPolymorph) is not { } ghoul)
            return;

        EnsureComp<RadiationHealingComponent>(ghoul);

        // Wizden holds one damage modifier set id per entity. Keep the ghoul mob's own set if it has one.
        if (!TryComp<DamageableComponent>(ghoul, out var ghoulDamageable))
            return;

        if (ghoulDamageable.DamageModifierSetId is null)
            _damageable.SetDamageModifierSetId((ghoul, ghoulDamageable), GhoulDamageSet);

        // Revive just outside of crit instead of full heal.
        // Heal all damage first to leave Dead state, then re-apply enough damage
        // to land just outside of crit.
        if (TryComp<MobThresholdsComponent>(ghoul, out var thresholds))
        {
            _mobThreshold.SetAllowRevives(ghoul, true, thresholds);
            _damageable.SetAllDamage((ghoul, ghoulDamageable), FixedPoint2.Zero);

            // Read the crit threshold; fall back to 100 if not defined
            if (!_mobThreshold.TryGetThresholdForState(ghoul, MobState.Critical, out var critThreshold, thresholds))
                critThreshold = FixedPoint2.New(FallbackCritThreshold);

            // Apply airloss damage equal to crit threshold minus a little breathing room
            // Changed from blunt to prevent Bloody Mess characters from getting all their limbs gibbed
            var critDamage = new DamageSpecifier();
            critDamage.DamageDict["Asphyxiation"] = critThreshold.Value - component.Recovery;
            _damageable.TryChangeDamage(ghoul, critDamage, ignoreResistances: true);

            _mobThreshold.SetAllowRevives(ghoul, false, thresholds);
        }
        else
        {
            // No thresholds component - heal and apply a default crit amount
            _damageable.SetAllDamage((ghoul, ghoulDamageable), FixedPoint2.Zero);
            var critDamage = new DamageSpecifier();
            critDamage.DamageDict["Asphyxiation"] = FixedPoint2.New(FallbackCritThreshold);
            _damageable.TryChangeDamage(ghoul, critDamage, ignoreResistances: true);
        }

        // Stamp the time component so Promethine chemistry can gatekeep reversal
        EnsureComp<GhoulificationTimeComponent>(ghoul);

        // 10% chance the victim is already going feral
        if (_random.Prob(component.FeralChance))
        {
            EnsureComp<FeralGhoulifyOverTimeComponent>(ghoul);
        }

        // Private message to the transforming player only.
        _popup.PopupEntity(Loc.GetString("ghoulify-on-death-self"), ghoul, ghoul);

        // Emote broadcast to nearby bystanders - emote system prefixes the entity name.
        _chat.TrySendInGameICMessage(ghoul,
            Loc.GetString("ghoulify-on-death-others"),
            InGameICChatType.Emote, ChatTransmitRange.Normal, ignoreActionBlocker: true);
    }
}
