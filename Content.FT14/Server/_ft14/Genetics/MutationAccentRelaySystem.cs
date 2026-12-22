// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Speech;
using Content.Shared._ft14.Genetics.Mutations;
using Content.Shared.Speech; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics;

/// <summary>
/// Relays <see cref="AccentGetEvent"/> from a mutated mob to its mutation entities, so accent
/// mutations (Elvis, Swedish, Chav, Medieval, Pig Latin, Heckacious Larincks, etc.) that keep
/// their accent components on the mutation entity actually transform the mob's speech.
/// This can't live in the shared <see cref="MutationRelaySystem"/> because AccentGetEvent
/// is defined in Content.Server.
/// </summary>
public sealed class MutationAccentRelaySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MutatableComponent, AccentGetEvent>(OnAccentGet);
    }

    private void OnAccentGet(EntityUid uid, MutatableComponent component, ref AccentGetEvent args) // #Cythisiax Edited - by-ref in Wizden
    {
        foreach (var mutation in component.Mutations.Values)
        {
            RaiseLocalEvent(mutation, ref args); // #Cythisiax Edited - Wizden AccentGetEvent is by-ref
        }
    }
}
