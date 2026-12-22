// #Cythisiax Added - offers the recipes on LatheStaticRecipesComponent whenever a lathe lists what it can make.
using Content.Shared.Lathe;

namespace Content.Server._ft14.Lathe;

public sealed partial class LatheStaticRecipesSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LatheStaticRecipesComponent, LatheGetRecipesEvent>(OnGetRecipes);
    }

    private void OnGetRecipes(EntityUid uid, LatheStaticRecipesComponent comp, LatheGetRecipesEvent args)
    {
        args.Recipes.UnionWith(comp.Recipes);
    }
}
