using System.Diagnostics.CodeAnalysis;
using Content.Client._ft14.Guidebook; // #Cythisiax Added - fork guidebook theme
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Guidebook.Richtext;

public sealed class Box : BoxContainer, IDocumentTag
{
    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        HorizontalExpand = true;
        control = this;

        if (args.TryGetValue("Margin", out var margin))
            Margin = new Thickness(float.Parse(margin));

        // #Cythisiax Added - fork: Spacing arg, no default gap
        if (args.TryGetValue("Spacing", out var spacing) && int.TryParse(spacing, out var spacingValue))
            SeparationOverride = spacingValue;
        else
            SeparationOverride = 0;

        if (args.TryGetValue("Orientation", out var orientation))
            Orientation = Enum.Parse<LayoutOrientation>(orientation);
        else
            Orientation = LayoutOrientation.Horizontal;

        if (args.TryGetValue("HorizontalAlignment", out var halign))
            HorizontalAlignment = Enum.Parse<HAlignment>(halign);
        else
            HorizontalAlignment = HAlignment.Stretch; // #Cythisiax Edited - fork: full-width boxes

        if (args.TryGetValue("VerticalAlignment", out var valign))
            VerticalAlignment = Enum.Parse<VAlignment>(valign);

        return true;
    }
}
