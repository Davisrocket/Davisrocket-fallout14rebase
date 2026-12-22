// #Cythisiax Added - the faction tabs above the job list, moved out of Wizden's HumanoidProfileEditor.Roles.cs unchanged
using Content.Shared.Roles;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    // #Cythisiax Added - faction tab filter for the job list (fork DepartmentPrototype.uiCategory)
    private DepartmentUICategory _jobUICategory = DepartmentUICategory.NoFaction;
    private bool _jobTabStripAdded;

    // #Cythisiax Added - puts the tab strip between the "preference unavailable" dropdown and the scrolling list, once
    private void EnsureJobTabStrip()
    {
        if (_jobTabStripAdded || JobList.Parent?.Parent is not BoxContainer outer)
            return;

        _jobTabStripAdded = true;
        var strip = Content.Client._ft14.JobTabs.JobTabStrip.Build(_jobUICategory, cat =>
        {
            _jobUICategory = cat;
            RefreshJobs();
        });
        outer.AddChild(strip);
        strip.SetPositionInParent(1);
    }
}
