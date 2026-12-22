// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUZPairedComponent.cs @ 6b9050983c; see ATTRIBUTION.md
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ZLevels.Core.Components;

/// <summary>
/// One half of a cross-z pair. The pairing system links this entity to the
/// nearest unpaired holder at the same world position Offset levels away.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CMUZPairedComponent : Component
{
    /// <summary>Deck distance to the twin: 1 is one level up, -1 one down.</summary>
    [DataField, AutoNetworkedField]
    public int Offset;

    /// <summary>Only twins of the same kind pair, e.g. "power" or "vent".</summary>
    [DataField]
    public string PairKind = string.Empty;

    [ViewVariables, AutoNetworkedField]
    public EntityUid? Twin;
}
