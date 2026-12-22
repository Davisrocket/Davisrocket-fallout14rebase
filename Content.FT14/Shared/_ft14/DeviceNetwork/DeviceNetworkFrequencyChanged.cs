// #Cythisiax Added - ported from fork Content.Shared/_Goobstation/DeviceNetwork/DeviceNetworkFrequencyChanged.cs
namespace Content.Shared._ft14.DeviceNetwork;

[ByRefEvent]
public record struct DeviceNetworkFrequencyChangedEvent(uint? OldFrequency, uint? NewFrequency)
{
    public bool Cancelled;
}
