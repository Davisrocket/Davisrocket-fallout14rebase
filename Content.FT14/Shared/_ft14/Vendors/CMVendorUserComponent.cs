// #Cythisiax Added - ported from fork Content.*/_RMC/Vendors/CMVendorUserComponent.cs (CMAutomatedVendor job-gated vendor system)
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Vendors;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CMVendorUserComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Points;

    [DataField, AutoNetworkedField]
    public Dictionary<string, int> SectionPurchases = new();
}

