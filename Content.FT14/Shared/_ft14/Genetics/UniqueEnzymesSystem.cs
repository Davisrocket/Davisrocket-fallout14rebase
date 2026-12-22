// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Humanoid;
using Content.Shared._ft14.Genetics.Mutations;

namespace Content.Shared._ft14.Genetics;

/// <summary>
/// Reads and applies the identity data stored by genetics. Nuclear-14 keeps forensic fingerprints server-side,
/// so fingerprint application is handled by the server integration while appearance remains shared.
/// </summary>
public sealed partial class UniqueEnzymesSystem : EntitySystem
{
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private MutationSystem _mutation = default!;
    [Dependency] private GeneticsAppearanceSystem _appearance = default!; // #Cythisiax Edited - Wizden visual body

    // #Cythisiax Edited - Wizden visual body + HumanoidProfile instead of HumanoidAppearance
    public void ChangeEnzymes(EntityUid mob, UniqueEnzymes enzymes)
    {
        if (!_mutation.CanMutate(mob))
            return;

        _meta.SetEntityName(mob, enzymes.Name);
        _appearance.TrySetColors(mob, enzymes.SkinColor, enzymes.EyeColor);
        _appearance.SetSexAndGender(mob, enzymes.Sex, enzymes.Gender);
    }

    public UniqueEnzymes GetEnzymes(EntityUid mob)
    {
        var profile = _appearance.GetProfile(mob);
        var humanoid = CompOrNull<HumanoidProfileComponent>(mob);
        return new UniqueEnzymes(
            Name(mob),
            null,
            humanoid?.Sex,
            humanoid?.Gender,
            profile?.EyeColor,
            profile?.SkinColor);
    }
}
