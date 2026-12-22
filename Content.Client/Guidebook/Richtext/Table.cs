using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;
using Content.Client._ft14.Guidebook; // #Cythisiax Added - fork guidebook theme
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Guidebook.Richtext;

[UsedImplicitly]
public sealed class Table : TableContainer, IDocumentTag
{
    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        HorizontalExpand = true;
        Margin = new Thickness(0, 0, 0, GuidebookTheme.ComponentBottomMargin); // #Cythisiax Added - fork block spacing
        control = this;

        if (!args.TryGetValue("Columns", out var columns) || !int.TryParse(columns, out var columnsCount))
        {
            Log.Error("Guidebook tag \"Table\" does not specify required property \"Columns.\"");
            control = null;
            return false;
        }

        Columns = columnsCount;

        return true;
    }
}
