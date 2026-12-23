using System.Diagnostics.CodeAnalysis;
using Content.Shared.Kitchen.Components;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared.Kitchen.EntitySystems;

// A raw meat also counts as the meats it is a variant of, so brahmin steak works where rad meat is asked for.
public abstract partial class MicrowaveSystem
{
    private static readonly ProtoId<TagPrototype> F14RawTag = "Raw";
    private static readonly ProtoId<TagPrototype> F14MeatTag = "Meat";

    [Dependency] private TagSystem _f14Tag = default!;

    /// <summary>
    /// The prototypes a raw meat is a variant of, nearest first.
    /// </summary>
    private IEnumerable<EntProtoId> F14ParentMeats(EntityUid item)
    {
        if (!_f14Tag.HasTag(item, F14RawTag) && !_f14Tag.HasTag(item, F14MeatTag))
            yield break;

        var parents = MetaData(item).EntityPrototype?.Parents;
        while (parents is { Length: > 0 })
        {
            var parentId = parents[0];
            yield return parentId;

            // Abstract parents are not indexed, which ends the walk.
            if (!ProtoMan.TryIndex<EntityPrototype>(parentId, out var parent))
                yield break;

            parents = parent.Parents;
        }
    }

    /// <summary>
    /// Picks a recipe that needs a parent meat when it uses more of what is inside than the exact match.
    /// </summary>
    private PortionedRecipe? F14GetParentMeatRecipe(EntityUid microwave,
        List<EntityUid> items,
        CookingIngredients ingredients,
        uint cookTime,
        PortionedRecipe? exact)
    {
        var loose = new CookingIngredients(new Dictionary<EntProtoId, int>(ingredients.Solids),
            ingredients.Stacks,
            ingredients.Reagents);

        foreach (var item in items)
        {
            foreach (var parent in F14ParentMeats(item))
            {
                loose.AddSolid(parent, _stack.GetCount(item));
            }
        }

        if (GetRecipe(microwave, loose, cookTime) is not { } looseRecipe)
            return exact;

        if (exact is not { } exactRecipe)
            return looseRecipe;

        if (!ProtoMan.Resolve(looseRecipe.Recipe, out var looseProto)
            || !ProtoMan.Resolve(exactRecipe.Recipe, out var exactProto))
            return exact;

        return looseProto.Ingredients.Count() > exactProto.Ingredients.Count() ? looseRecipe : exact;
    }

    /// <summary>
    /// The solid this item pays for in a recipe: itself, or else a parent meat.
    /// </summary>
    private bool F14TryGetSpendId(EntityUid item,
        Dictionary<EntProtoId, int> toSpend,
        [NotNullWhen(true)] out EntProtoId? spendId)
    {
        if (TryGetSolidId(item, out spendId) && toSpend.ContainsKey(spendId.Value))
            return true;

        foreach (var parent in F14ParentMeats(item))
        {
            if (!toSpend.ContainsKey(parent))
                continue;

            spendId = parent;
            return true;
        }

        spendId = null;
        return false;
    }
}
