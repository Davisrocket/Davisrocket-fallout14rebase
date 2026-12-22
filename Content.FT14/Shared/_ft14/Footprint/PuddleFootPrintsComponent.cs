// #Cythisiax Added - ported from fork Content.Shared/Footprint/PuddleFootPrintsComponent.cs
using Content.Shared.FixedPoint;

namespace Content.Shared._ft14.Footprint;

[RegisterComponent]
public sealed partial class PuddleFootPrintsComponent : Component
{
    /// <summary>
    ///     Ratio between puddle volume and the amount of reagents that can be transferred from it.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public FixedPoint2 SizeRatio = 0.15f;
}
