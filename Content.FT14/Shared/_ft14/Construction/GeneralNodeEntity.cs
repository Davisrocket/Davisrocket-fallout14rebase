// #Cythisiax Added - ported from fork Content.Server/Construction/NodeEntities/GeneralNodeEntity.cs
using Content.Shared.Construction;
using JetBrains.Annotations;

namespace Content.Shared._ft14.Construction;

/// <summary>
/// Graph node entity looked up on the object being worked on, from its <see cref="GeneralConstructsComponent"/>.
/// </summary>
[UsedImplicitly]
[DataDefinition]
public sealed partial class GeneralNodeEntity : IGraphNodeEntity
{
    [DataField(required: true)]
    public string ProtoKey = string.Empty;

    public string? GetId(EntityUid? uid, EntityUid? userUid, GraphNodeEntityArgs args)
    {
        if (args.EntityManager.Deleted(uid) ||
            !args.EntityManager.TryGetComponent<GeneralConstructsComponent>(uid, out var comp) ||
            !comp.GeneralEnts.TryGetValue(ProtoKey, out var id))
            return null;

        return id.Id;
    }
}
