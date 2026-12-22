// #Cythisiax Added - moved out of Wizden's HumanoidProfileSystem.cs unchanged
using Content.Shared.Examine;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.IdentityManagement;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects.Components.Localization;
using Robust.Shared.Prototypes;

namespace Content.Shared.Humanoid;

public sealed partial class HumanoidProfileSystem
{
    // #Cythisiax Added - lets fork genetics (UniqueEnzymesSystem) swap identity sex/gender without a full character profile
    public void SetSexAndGender(Entity<HumanoidProfileComponent?> ent, Sex? sex, Robust.Shared.Enums.Gender? gender) // #Cythisiax Added
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        if (sex is { } newSex)
            ent.Comp.Sex = newSex;

        if (gender is { } newGender)
        {
            ent.Comp.Gender = newGender;
            if (TryComp<GrammarComponent>(ent, out var grammar))
                _grammar.SetGender((ent, grammar), newGender);
        }

        Dirty(ent);
    }
}
