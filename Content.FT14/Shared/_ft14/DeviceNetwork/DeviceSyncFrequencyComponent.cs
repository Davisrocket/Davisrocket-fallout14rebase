// #Cythisiax Added - ported from fork Content.Shared/_Goobstation/DeviceNetwork/DeviceSyncFrequencyComponent.cs
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.DeviceNetwork;

/// <summary>
/// Forces a device to have the same synchronized frequency as some other source device when it changes.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class DeviceSyncFrequencyComponent : Component
{

}
