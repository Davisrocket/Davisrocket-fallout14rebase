using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.Lathe;

/// <summary>
/// Who last queued each recipe on a lathe.
/// </summary>
[RegisterComponent, Access(typeof(LatheSystem))]
public sealed partial class LatheCraftersComponent : Component
{
    [ViewVariables]
    public Dictionary<ProtoId<LatheRecipePrototype>, EntityUid> Crafters = new();
}
