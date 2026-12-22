// #Cythisiax Added - losing limbs on Wizden nubody, reworked from the fork's Shitmed leg handling and missing-part
// equipment block (SharedBodySystem). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared.Inventory;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Medical.LimbLoss;

/// <summary>
/// Body that lacks legs, or every part an equipment slot sits on. Only present while something is missing.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(F14LimbLossSystem))]
public sealed partial class F14LimbLossComponent : Component
{
    /// <summary>Legs the body was built with.</summary>
    [DataField, AutoNetworkedField]
    public int RequiredLegs;

    /// <summary>How many of those are gone. Above zero the body cannot stand.</summary>
    [DataField, AutoNetworkedField]
    public int MissingLegs;

    /// <summary>Slots that nothing can be put in.</summary>
    [DataField, AutoNetworkedField]
    public SlotFlags BlockedSlots = SlotFlags.NONE;
}
