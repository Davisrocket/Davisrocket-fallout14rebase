// #Cythisiax Added - faction announcements, moved out of Wizden's AdminAnnounceWindow.xaml.cs unchanged
using Content.Shared.Administration;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Administration.UI;

public sealed partial class AdminAnnounceWindow
{
    private void AddFactionAnnounceItems()
    {
        // #Cythisiax Added - fork faction-targeted announce options
        AnnounceMethod.AddItem(_localization.GetString("admin-announce-type-faction-legion"));
        AnnounceMethod.SetItemMetadata(2, AdminAnnounceType.FactionLegion);
        AnnounceMethod.AddItem(_localization.GetString("admin-announce-type-faction-ncr"));
        AnnounceMethod.SetItemMetadata(3, AdminAnnounceType.FactionNCR);
        AnnounceMethod.AddItem(_localization.GetString("admin-announce-type-faction-bos"));
        AnnounceMethod.SetItemMetadata(4, AdminAnnounceType.FactionBOS);
        AnnounceMethod.AddItem(_localization.GetString("admin-announce-type-faction-enclave"));
        AnnounceMethod.SetItemMetadata(5, AdminAnnounceType.FactionEnclave);
    }

    private void ApplyFactionAnnouncer(OptionButton.ItemSelectedEventArgs args)
    {
        // #Cythisiax Edited - faction types keep the sender editable and prefill the faction speaker
        var type = (AdminAnnounceType?) args.Button.SelectedMetadata ?? AdminAnnounceType.Station;
        Announcer.Editable = type != AdminAnnounceType.Server;
        Announcer.Text = type switch
        {
            AdminAnnounceType.FactionLegion => _localization.GetString("admin-announce-faction-sender-legion"),
            AdminAnnounceType.FactionNCR => _localization.GetString("admin-announce-faction-sender-ncr"),
            AdminAnnounceType.FactionBOS => _localization.GetString("admin-announce-faction-sender-bos"),
            AdminAnnounceType.FactionEnclave => _localization.GetString("admin-announce-faction-sender-enclave"),
            _ => _localization.GetString("admin-announce-announcer-default"),
        };
    }
}
