namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    /// <summary>
    /// Refreshes traits selector
    /// </summary>
    public void RefreshTraits()
    {
        // #Cythisiax Edited - Fallout14 shows traits as the Perks and Pets tabs (Content.FT14 partial) instead of one list
        RefreshPerkTabs();
    }
}
