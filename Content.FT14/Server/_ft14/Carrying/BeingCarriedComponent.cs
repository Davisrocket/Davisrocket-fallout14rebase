// #Cythisiax Added - ported from fork Content.Server/Carrying/BeingCarriedComponent.cs
using Content.Shared.DoAfter;

namespace Content.Server._ft14.Carrying;

/// <summary>
/// Stores the carrier of an entity that is currently being carried.
/// </summary>
[RegisterComponent]
public sealed partial class BeingCarriedComponent : Component
{
    public EntityUid Carrier = default!;

    /// <summary>
    /// The struggle-free do-after currently running, if any.
    /// </summary>
    public DoAfterId? EscapeDoAfter;
}
