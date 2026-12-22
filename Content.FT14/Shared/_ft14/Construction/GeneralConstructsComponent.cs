// #Cythisiax Added - ported from fork Content.Shared/Construction/Components/GeneralConstructsComponent.cs
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Construction;

/// <summary>
/// Lets one construction graph serve many entities. Each entity lists what it turns into,
/// keyed by the protoKey that <see cref="GeneralNodeEntity"/> asks for.
/// </summary>
[RegisterComponent]
public sealed partial class GeneralConstructsComponent : Component
{
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<string, EntProtoId> GeneralEnts = new();
}
