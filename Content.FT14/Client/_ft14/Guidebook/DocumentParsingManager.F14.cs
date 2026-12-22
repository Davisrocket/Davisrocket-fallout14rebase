// #Cythisiax Added - the fork guidebook theme builders, moved out of Wizden's DocumentParsingManager.static.cs
using Content.Client._ft14.Guidebook;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Robust.Client.UserInterface.Control;
using static Robust.Client.UserInterface.Controls.BoxContainer;

namespace Content.Client.Guidebook;

public sealed partial class DocumentParsingManager
{
    // #Cythisiax Edited - fork: page titles go through the guidebook heading theme
    private static Control CreateF14PageTitle(string text)
    {
        var label = new Label { Text = text };
        GuidebookTheme.ApplyPageTitle(label);
        return (Control) label;
    }

    // #Cythisiax Edited - fork: section titles go through the guidebook heading theme
    private static Control CreateF14SectionTitle(string text)
    {
        var label = new Label { Text = text };
        GuidebookTheme.ApplySectionTitle(label);
        return (Control) label;
    }

    private static BoxContainer CreateF14ListItem(Control control)
    {
        // #Cythisiax Edited - fork: themed bullet, indent and item spacing
        if (control is RichTextLabel rt)
            rt.Margin = new Thickness(0);

        return new BoxContainer
        {
            Children =
            {
                new Label
                {
                    Text = ListBullet,
                    FontColorOverride = GuidebookTheme.SubSectionColor,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VAlignment.Top,
                },
                control,
            },
            HorizontalExpand = true,
            Margin = new Thickness(GuidebookTheme.ListIndent, 0, 0, GuidebookTheme.ListItemBottomMargin),
            Orientation = LayoutOrientation.Horizontal,
        };
    }
}
