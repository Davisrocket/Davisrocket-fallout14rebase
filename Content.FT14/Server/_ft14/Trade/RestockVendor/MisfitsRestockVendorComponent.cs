using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Trade.RestockVendor;

/// <summary>
/// #Cythisiax Added - turns a caravan style store into a restock vendor. The buy list starts with a set stock,
/// selling an item back into it refills that item's stock up to where it started, and it won't take more
/// than it has room for. People in the no pay department can restock it but don't get caps for it
/// </summary>
[RegisterComponent]
public sealed partial class MisfitsRestockVendorComponent : Component
{
    /// <summary>
    /// Jobs in this department restock the vendor for free and can't buy from it, so they can't farm caps
    /// off their own meds or skip making them
    /// </summary>
    [DataField]
    public ProtoId<DepartmentPrototype>? NoPayDepartment;
}
