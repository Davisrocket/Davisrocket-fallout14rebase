// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Bed.Sleep;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics.Components;
using Content.Shared.StatusEffectNew;

namespace Content.Server._ft14.Medical.Surgery;

public sealed partial class F14SurgerySystem
{
    [Dependency] private F14SurgeryCleanSystem _clean = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private readonly HashSet<string> _dirtyDnas = new();

    // Contamination is applied straight from the step, so there is nothing to subscribe to.
    private void InitializeContamination()
    {
    }

    /// <summary>
    /// Run when a step is finished: sepsis from whatever the surgeon brought along, then soil the gloves and tools.
    /// </summary>
    private void ApplyContamination(EntityUid user, EntityUid body, IReadOnlyList<EntityUid> tools, F14SurgeryStepPrototype step)
    {
        if (HasComp<F14SurgerySanitizedComponent>(user))
            return;

        // Animals have no sepsis, but still soil the instruments.
        TryComp<DnaComponent>(body, out var patientDna);
        EntityUid? gloves = _inventory.TryGetSlotEntity(user, "gloves", out var worn) ? worn : null;

        if (patientDna != null && TryComp<F14SurgeryContaminableComponent>(body, out var contaminable))
        {
            var dirtiness = TotalDirtiness(gloves, tools, patientDna.DNA, contaminable);
            var damage = SepsisDamage(contaminable, dirtiness);
            if (damage > 0)
            {
                var sepsis = new DamageSpecifier(_proto.Index(contaminable.SepsisDamageType), damage);
                _damageable.TryChangeDamage(body, sepsis, ignoreResistances: true, origin: user);
            }
        }

        if (step.Dirtiness <= 0)
            return;

        if (gloves is { } glovesUid)
        {
            _clean.AddDirt(glovesUid, step.Dirtiness);
            _clean.AddDna(glovesUid, patientDna?.DNA);
        }

        foreach (var tool in tools)
        {
            // Only actual surgery tools, not the organ or limb going in
            if (!IsSurgeryTool(tool))
                continue;

            _clean.AddDirt(tool, step.Dirtiness);
            _clean.AddDna(tool, patientDna?.DNA);
        }
    }

    private bool IsUnderAnesthesia(EntityUid body)
    {
        return HasComp<F14AnesthesiaComponent>(body) || _statusEffects.HasEffectComp<ForcedSleepingStatusEffectComponent>(body);
    }

    private bool IsSurgeryTool(EntityUid item)
    {
        foreach (var kind in Enum.GetValues<F14SurgeryToolKind>())
        {
            if (kind is F14SurgeryToolKind.Organ or F14SurgeryToolKind.Limb)
                continue;

            if (TryGetToolSpeed(item, kind, out _))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Dirt on the gloves and tools, plus a penalty for every DNA on them that is not the patient's.
    /// </summary>
    private FixedPoint2 TotalDirtiness(
        EntityUid? gloves,
        IReadOnlyList<EntityUid> tools,
        string? patientDna,
        F14SurgeryContaminableComponent contaminable)
    {
        var total = FixedPoint2.Zero;
        _dirtyDnas.Clear();

        if (gloves is { } glovesUid)
            total += GatherDirt(glovesUid);

        foreach (var tool in tools)
        {
            total += GatherDirt(tool);
        }

        if (patientDna != null)
            _dirtyDnas.Remove(patientDna);

        return total + contaminable.CrossContaminationDirtinessLevel * _dirtyDnas.Count;
    }

    private FixedPoint2 GatherDirt(EntityUid item)
    {
        if (TryComp<F14SurgeryCrossContaminationComponent>(item, out var germs))
            _dirtyDnas.UnionWith(germs.DNAs);

        return TryComp<F14SurgeryDirtinessComponent>(item, out var dirt) ? dirt.Dirtiness : FixedPoint2.Zero;
    }

    /// <summary>Grows with the square of the dirt above the threshold, up to the step limit.</summary>
    private static FixedPoint2 SepsisDamage(F14SurgeryContaminableComponent comp, FixedPoint2 dirtiness)
    {
        if (comp.DirtinessThreshold > dirtiness)
            return FixedPoint2.Zero;

        var excess = (dirtiness - comp.DirtinessThreshold).Float();
        var extra = excess * excess / comp.InverseDamageCoefficient.Float();

        return FixedPoint2.Min(FixedPoint2.New(extra) + comp.BaseDamage, comp.ToxinStepLimit);
    }
}
