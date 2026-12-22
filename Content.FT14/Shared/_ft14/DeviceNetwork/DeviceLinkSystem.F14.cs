// #Cythisiax Added - port removal, moved out of Wizden's DeviceLinkSystem.Ports.cs unchanged
using Content.Shared.DeviceLinking.Components;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeviceLinking.Systems;

public sealed partial class DeviceLinkSystem
{
    // #Cythisiax Added - Fallout14 factory machines add and remove automation-slot ports at runtime.
    /// <summary>
    /// Convenience function to remove a source port from an entity.
    /// </summary>
    [PublicAPI]
    public void RemoveSourcePort(Entity<DeviceLinkSourceComponent?> ent, ProtoId<SourcePortPrototype> port)
    {
        if (!Resolve(ent, ref ent.Comp, false) || !ent.Comp.Ports.Remove(port))
            return;
        Dirty(ent);
    }

    // #Cythisiax Added - Fallout14 factory machines add and remove automation-slot ports at runtime.
    /// <summary>
    /// Convenience function to remove a sink port from an entity.
    /// </summary>
    [PublicAPI]
    public void RemoveSinkPort(Entity<DeviceLinkSinkComponent?> ent, ProtoId<SinkPortPrototype> port)
    {
        if (!Resolve(ent, ref ent.Comp, false) || !ent.Comp.Ports.Remove(port))
            return;
        DirtyField(ent, ent.Comp, nameof(DeviceLinkSinkComponent.Ports));
    }
}
