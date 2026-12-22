// #Cythisiax Added - ported from fork Content.Shared/Nyanotrasen/Laundry/SharedLaundry.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Laundry;

// Fork YAML places `type: WashingMachine`, so the component is named to match it.
[RegisterComponent]
public sealed partial class WashingMachineComponent : Component { }

[Serializable, NetSerializable]
public enum WashingMachineVisualState : byte
{
    Broken,
}
