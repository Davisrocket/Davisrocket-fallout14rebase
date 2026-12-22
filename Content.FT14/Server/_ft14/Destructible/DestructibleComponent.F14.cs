// #Cythisiax Added - F14Thresholds, moved out of Wizden's DestructibleComponent.cs unchanged
using Content.Server.Destructible.Thresholds;
using Robust.Shared.Serialization;

namespace Content.Server.Destructible;

public sealed partial class DestructibleComponent : ISerializationHooks
{
    // #Cythisiax Added - Fallout14 prototypes were written for a Destructible whose child thresholds REPLACED the
    // parent's. Wizden's Thresholds always push inheritance (a child keeps every ancestor's threshold too), so a
    // fork window broke at its Wizden parent's 80 damage into plain shards. f14Thresholds is an ordinary field: a
    // child's list replaces its parent's, and when set it is the component's whole threshold list.
    [DataField(customTypeSerializer: typeof(DamageThresholdsSerializer))]
    public List<DamageThreshold>? F14Thresholds;

    void ISerializationHooks.AfterDeserialization()
    {
        if (F14Thresholds is { Count: > 0 })
            Thresholds = F14Thresholds;
    }
}
