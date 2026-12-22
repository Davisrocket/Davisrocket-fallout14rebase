// #Cythisiax Added - ported from fork Content.Shared/Footprint/FootPrintVisuals.cs
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Footprint;

[Serializable, NetSerializable]
public enum FootPrintVisuals : byte
{
    BareFootPrint,
    ShoesPrint,
    SuitPrint,
    Dragging
}

[Serializable, NetSerializable]
public enum FootPrintVisualState : byte
{
    State,
    Color
}

[Serializable, NetSerializable]
public enum FootPrintVisualLayers : byte
{
    Print
}
