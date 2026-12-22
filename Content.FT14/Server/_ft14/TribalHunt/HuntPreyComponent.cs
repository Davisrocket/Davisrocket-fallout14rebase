// #Cythisiax Added - marks every hunt prey and says what trophy it gives
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.TribalHunt;

/// <summary>
/// Put on every creature the hunt spawner makes. Stays on the corpse after death.
/// </summary>
[RegisterComponent]
public sealed partial class HuntPreyComponent : Component
{
    [DataField]
    public EntProtoId Trophy = "TribalHuntTrophy";

    [DataField]
    public int TrophyCount = 1;

    [DataField]
    public bool Legendary;
}

/// <summary>
/// Raised broadcast by the spawner system when a hunt prey dies.
/// </summary>
public sealed class HuntPreyKilledEvent : EntityEventArgs
{
    public readonly EntityUid Prey;

    public HuntPreyKilledEvent(EntityUid prey)
    {
        Prey = prey;
    }
}
