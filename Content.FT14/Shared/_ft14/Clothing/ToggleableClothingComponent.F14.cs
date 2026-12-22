// #Cythisiax Added - multi-piece suit fields and UI types, moved out of Wizden's ToggleableClothingComponent.cs unchanged
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Clothing.Components;

public sealed partial class ToggleableClothingComponent
{
    /// <summary>
    ///     #Cythisiax Added - inventory slot to clothing prototype map for suits that attach several pieces at once
    ///     (Fallout14 power armor). Each piece is spawned into the container and toggled together by the action.
    /// </summary>
    [DataField]
    public Dictionary<string, EntProtoId> ClothingPrototypes = new();

    /// <summary>
    ///     #Cythisiax Added - every spawned attached piece mapped to the inventory slot it equips to.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<EntityUid, string> ClothingUids = new();

    // #Cythisiax Added - Fallout14 power armor: refuse to unequip the suit while any attached piece is deployed.
    /// <summary>
    ///     If true it will block unequip of this entity until all attached clothing are removed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool BlockUnequipWhenAttached;

    // #Cythisiax Added - Fallout14 power armor: when false, a slot that is already occupied is skipped on deploy.
    // When true, the occupying item is moved into the attached piece and returned when the piece is retracted.
    /// <summary>
    ///     If true all attached will replace already equipped clothing on equip attempt.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool ReplaceCurrentClothing;
}

/// <summary>
///     #Cythisiax Added - key of the bound UI that lets the wearer toggle individual pieces of a multi-piece suit.
/// </summary>
[Serializable, NetSerializable]
public enum ToggleClothingUiKey : byte
{
    Key
}

/// <summary>
///     #Cythisiax Added - sent by the piece-toggle UI with the attached piece the player picked.
/// </summary>
[Serializable, NetSerializable]
public sealed class ToggleableClothingUiMessage : BoundUserInterfaceMessage
{
    public NetEntity AttachedClothingUid;

    public ToggleableClothingUiMessage(NetEntity attachedClothingUid)
    {
        AttachedClothingUid = attachedClothingUid;
    }
}
