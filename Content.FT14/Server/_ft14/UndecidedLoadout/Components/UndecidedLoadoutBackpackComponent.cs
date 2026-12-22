// #Cythisiax Added - ported from fork Content.Client/UndecidedLoadout or F14Pending UndecidedLoadout
using Content.Server._ft14.UndecidedLoadout.Systems;
using Content.Shared._ft14.UndecidedLoadout;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.UndecidedLoadout.Components;

/// <summary>
/// This component stores the possible contents of the backpack,
/// which can be selected via the interface.
/// </summary>
[RegisterComponent, Access(typeof(UndecidedLoadoutBackpackSystem))]
public sealed partial class UndecidedLoadoutBackpackComponent : Component
{
    /// <summary>
    /// List of sets available for selection
    /// </summary>
    [DataField]
    public List<ProtoId<UndecidedLoadoutBackpackSetPrototype>> PossibleSets = new();

    [DataField]
    public List<int> SelectedSets = new();

    [DataField]
    public SoundSpecifier ApproveSound = new SoundPathSpecifier("/Audio/Effects/rustle1.ogg");
}
