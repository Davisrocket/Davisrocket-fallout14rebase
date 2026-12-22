using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.TribalHunt;

/// <summary>
/// Grants the elder action that starts a timed tribal hunt contract.
/// </summary>
[RegisterComponent]
public sealed partial class TribalHuntLeaderComponent : Component
{
    [DataField]
    public EntProtoId<InstantActionComponent> StartAction = "ActionTribalStartHunt";

    [DataField]
    public EntityUid? StartActionEntity;

    /// <summary>
    /// Department used for participant validation.
    /// </summary>
    [DataField]
    public string TargetDepartment = "Tribe";

    // #Cythisiax Removed - offerings, duration and reward now come from the hunt pools
    [DataField]
    public HashSet<string>? ActivatorJobs;
}
