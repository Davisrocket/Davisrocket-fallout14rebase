// #Cythisiax Added - faction tab strip for the lobby job priority list and the late-join list, ported from the fork
// (DepartmentPrototype.uiCategory). Departments are grouped under No Faction | Minor Factions | Major Factions |
// Whitelist; departments that never set a uiCategory stay in the first tab.
using Content.Shared.Roles;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._ft14.JobTabs;

public static class JobTabStrip
{
    private static readonly (DepartmentUICategory Category, string LocKey)[] Tabs =
    {
        (DepartmentUICategory.NoFaction, "job-tab-no-faction"),
        (DepartmentUICategory.MinorFaction, "job-tab-minor-factions"),
        (DepartmentUICategory.MajorFaction, "job-tab-major-factions"),
        (DepartmentUICategory.Whitelist, "job-tab-whitelist"),
    };

    /// <summary>
    /// Builds the toggle button row. Pressing a tab calls <paramref name="onSelected"/>; the caller rebuilds its list.
    /// </summary>
    public static BoxContainer Build(DepartmentUICategory selected, Action<DepartmentUICategory> onSelected)
    {
        var strip = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            Margin = new Thickness(0, 2, 0, 2),
        };

        var buttons = new List<(Button Button, DepartmentUICategory Category)>();
        foreach (var (category, locKey) in Tabs)
        {
            var button = new Button
            {
                Text = Loc.GetString(locKey),
                HorizontalExpand = true,
                ToggleMode = true,
                Pressed = category == selected,
            };
            var captured = category;
            button.OnPressed += _ =>
            {
                foreach (var entry in buttons)
                    entry.Button.Pressed = entry.Button == button;

                onSelected(captured);
            };
            buttons.Add((button, category));
            strip.AddChild(button);
        }

        return strip;
    }
}
