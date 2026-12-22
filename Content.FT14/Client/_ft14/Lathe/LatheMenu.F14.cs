// #Cythisiax Added - lists a recipe's item costs in the lathe tooltip.
using System.Text;
using Content.Shared.Research.Prototypes;

namespace Content.Client.Lathe.UI;

public sealed partial class LatheMenu
{
    private void AppendItemCosts(StringBuilder sb, LatheRecipePrototype recipe)
    {
        foreach (var (item, amount) in recipe.Items)
        {
            var name = _prototypeManager.Index(item).Name;
            sb.AppendLine(Loc.GetString("lathe-recipe-tooltip-item", ("amount", amount), ("item", name)));
        }
    }
}
