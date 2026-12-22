using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Areas;

// #Cythisiax Edited - moved from Content.Server to Content.Shared; the Access(AreaSystem, AreasCommand) attribute is dropped because those types live in the server assembly
/// <summary>Per-grid tile to area map, written by the areas:save command and read by AreaSystem.</summary>
[RegisterComponent]
public sealed partial class AreaGridComponent : Component
{
    [DataField]
    public Dictionary<Vector2i, EntProtoId<AreaComponent>> Areas = new();

    [DataField]
    public Dictionary<EntProtoId<AreaComponent>, EntityUid> AreaEntities = new();
}
