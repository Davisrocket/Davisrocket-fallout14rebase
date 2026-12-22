using System;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.TribalHunt;

/// <summary>
/// Marks entities that can receive and interact with tribal hunt GUI updates.
/// </summary>
[RegisterComponent]
public sealed partial class TribalHuntParticipantComponent : Component
{
    [DataField]
    public EntProtoId<InstantActionComponent> OpenTrackerAction = "ActionTribalToggleHuntGui";

    [DataField]
    public EntityUid? OpenTrackerActionEntity;

    [DataField]
    public EntProtoId<InstantActionComponent> StartMinorHuntAction = "ActionTribalStartMinorHunt";

    [DataField]
    public EntityUid? StartMinorHuntActionEntity;

    [DataField]
    public string TargetDepartment = "Tribe";

    // #Cythisiax Removed - minor hunt duration and reward now come from the hunt pools
}
