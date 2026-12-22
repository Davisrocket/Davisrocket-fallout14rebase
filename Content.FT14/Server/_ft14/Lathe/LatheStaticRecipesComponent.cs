// #Cythisiax Added - the fork's `staticRecipes` list for lathes. Wizden's LatheComponent only takes recipe packs (staticPacks), so the
// fork's workbench recipe lists live on this component instead and LatheStaticRecipesSystem adds them to what the lathe offers.
using Content.Shared.Research.Prototypes;

namespace Content.Server._ft14.Lathe;

[RegisterComponent]
public sealed partial class LatheStaticRecipesComponent : Component
{
    [DataField]
    public List<ProtoId<LatheRecipePrototype>> Recipes = new();
}
