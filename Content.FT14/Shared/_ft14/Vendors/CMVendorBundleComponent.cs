// #Cythisiax Added - ported from fork Content.*/_RMC/Vendors/CMVendorBundleComponent.cs (CMAutomatedVendor job-gated vendor system)
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Vendors;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CMVendorBundleComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<EntProtoId> Bundle = new();
}

