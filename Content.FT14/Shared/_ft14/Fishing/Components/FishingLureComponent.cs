// #Cythisiax Added - ported from fork Content.Shared/_Goobstation/Fishing/Components/FishingLureComponent.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Fishing.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FishingLureComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid FishingRod;

    [DataField, AutoNetworkedField]
    public EntityUid? AttachedEntity;

    [ViewVariables]
    public TimeSpan NextUpdate;

    [DataField]
    public float UpdateInterval = 1f;
}
