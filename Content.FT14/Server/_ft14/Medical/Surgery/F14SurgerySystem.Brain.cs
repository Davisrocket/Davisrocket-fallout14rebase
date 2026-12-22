// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Medical.Surgery;

// Lobotomy. The damage is remembered on the brain, and what it does to a person lasts as long as that brain is in them.
// Moving the mind along with a brain is Wizden's BrainSystem.
public sealed partial class F14SurgerySystem
{
    private static readonly ProtoId<OrganCategoryPrototype> BrainCategory = "Brain";

    // Our own status effects, so mending never takes away the same trouble had from somewhere else.
    private static readonly EntProtoId LobotomyClumsy = "F14StatusEffectClumsyLobotomy";
    private static readonly EntProtoId LobotomyRatvarian = "F14StatusEffectRatvarianLobotomy";

    private bool IsLobotomized(EntityUid body)
    {
        return FindInternalOrgan(body, BrainCategory) is { } brain && HasComp<F14LobotomizedBrainComponent>(brain);
    }

    private void Lobotomize(EntityUid body)
    {
        if (FindInternalOrgan(body, BrainCategory) is not { } brain)
            return;

        EnsureComp<F14LobotomizedBrainComponent>(brain);
        ApplyLobotomy(body);
    }

    private void MendBrain(EntityUid body)
    {
        if (FindInternalOrgan(body, BrainCategory) is not { } brain
            || !RemComp<F14LobotomizedBrainComponent>(brain))
            return;

        ClearLobotomy(body);
    }

    [SubscribeLocalEvent]
    private void OnLobotomizedBrainInserted(Entity<F14LobotomizedBrainComponent> brain, ref OrganGotInsertedEvent args)
    {
        ApplyLobotomy(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnLobotomizedBrainRemoved(Entity<F14LobotomizedBrainComponent> brain, ref OrganGotRemovedEvent args)
    {
        ClearLobotomy(args.Target);
    }

    private void ApplyLobotomy(EntityUid body)
    {
        // A severed head is a body too, but not a living one.
        if (TerminatingOrDeleted(body) || !HasComp<MobStateComponent>(body))
            return;

        _statusEffects.TrySetStatusEffectDuration(body, LobotomyClumsy);
        _statusEffects.TrySetStatusEffectDuration(body, LobotomyRatvarian);
    }

    private void ClearLobotomy(EntityUid body)
    {
        if (TerminatingOrDeleted(body))
            return;

        _statusEffects.TryRemoveStatusEffect(body, LobotomyClumsy);
        _statusEffects.TryRemoveStatusEffect(body, LobotomyRatvarian);
    }
}
