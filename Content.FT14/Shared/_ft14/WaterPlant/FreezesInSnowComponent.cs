// #Cythisiax Added - ported from fork Content.Shared/_Misfits/WaterPlant/FreezesInSnowComponent.cs
// Put this on a well and its water freezes while it is snowing.
// Nobody can draw water out of it until the snow stops.

using Robust.Shared.GameStates;
using Robust.Shared.Localization;

namespace Content.Shared._ft14.WaterPlant;

[RegisterComponent, NetworkedComponent]
public sealed partial class FreezesInSnowComponent : Component
{
    [DataField]
    public LocId FrozenMessage = "misfits-well-frozen";
}
