using Content.Shared._ft14.WastelandMap; // #Cythisiax Added - area boxes for the aiming map
using Robust.Shared.Serialization;



namespace Content.Shared._ft14.Mortar;



[Serializable, NetSerializable]

public enum MortarUiKey

{

    Key,

}



[Serializable, NetSerializable]

public sealed class MortarSetBuiMsg(Vector2i target, Vector2i dial) : BoundUserInterfaceMessage

{

    public Vector2i Target = target;

    public Vector2i Dial = dial;

}



/// Toggles the user's view between their body and the impact camera this mortar last put down.
[Serializable, NetSerializable]
public sealed class MortarCameraBuiMsg : BoundUserInterfaceMessage;



/// <summary>
/// #Cythisiax Added - the aiming map shown in the mortar window. Just the picture, the edges of the world it
/// covers and the area boxes. An empty texture path means this mortar gets no map
/// </summary>
[Serializable, NetSerializable]
public sealed class MortarMapBuiState(
    string texturePath,
    float boundsLeft,
    float boundsBottom,
    float boundsRight,
    float boundsTop,
    WastelandMapRegionBox[] regions) : BoundUserInterfaceState
{
    public readonly string TexturePath = texturePath;
    public readonly float BoundsLeft = boundsLeft;
    public readonly float BoundsBottom = boundsBottom;
    public readonly float BoundsRight = boundsRight;
    public readonly float BoundsTop = boundsTop;
    public readonly WastelandMapRegionBox[] Regions = regions;
}
