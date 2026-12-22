using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Delivery;

/// <summary>
/// Mail teleporter that drops its parcels on its own tile, addressed to its own faction, as the old mail teleporters did.
/// </summary>
[RegisterComponent]
public sealed partial class F14MailDropComponent : Component
{
    /// <summary>
    /// Only crew of these departments get parcels from here. Empty means every department.
    /// </summary>
    [DataField]
    public List<ProtoId<DepartmentPrototype>> Departments = new();

    [DataField]
    public List<ProtoId<DepartmentPrototype>> ExcludedDepartments = new();

    /// <summary>
    /// No new parcels while this many from here are still unopened.
    /// </summary>
    [DataField]
    public int MaxWaiting = 5;

    public List<EntityUid> Waiting = new();
}
