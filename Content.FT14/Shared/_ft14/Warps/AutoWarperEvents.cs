// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Warps/AutoWarperEvents.cs
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Warps;

[Serializable, NetSerializable]
public sealed class AutoWarperTravelEvent(float durationSeconds) : EntityEventArgs
{
    public readonly float DurationSeconds = durationSeconds;
}

[Serializable, NetSerializable]
public sealed class AutoWarperArrivalEvent(string placeName) : EntityEventArgs
{
    public readonly string PlaceName = placeName;
}
