// #Cythisiax Added - hunt pools are data now so prey and rewards can be tuned without code
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.TribalHunt;

/// <summary>
/// One tier of tribal hunt prey. The pool with the highest MinHunterWeight at or below
/// the war party weight is the one that gets used.
/// </summary>
[Prototype]
public sealed partial class HuntPoolPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Smallest war party weight that unlocks this pool.
    /// </summary>
    [DataField]
    public int MinHunterWeight;

    /// <summary>
    /// True for the deathclaw tier.
    /// </summary>
    [DataField]
    public bool Legendary;

    /// <summary>
    /// How long hunts rest after one from this pool ends.
    /// </summary>
    [DataField]
    public TimeSpan Rest = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long the hunt lasts once the prey spawns.
    /// </summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Warcry style speed reward on success.
    /// </summary>
    [DataField]
    public float RewardSpeedBonus = 0.1f;

    [DataField]
    public TimeSpan RewardDuration = TimeSpan.FromMinutes(3);

    /// <summary>
    /// One entry is picked at random for each hunt.
    /// </summary>
    [DataField(required: true)]
    public List<HuntPoolEntry> Members = new();
}

[DataDefinition]
public sealed partial class HuntPoolEntry
{
    [DataField(required: true)]
    public EntProtoId Entity;

    /// <summary>
    /// Prey name shown to players.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public int MinCount = 1;

    [DataField]
    public int MaxCount = 1;

    [DataField]
    public EntProtoId Trophy = "TribalHuntTrophy";

    [DataField]
    public int TrophyCount = 1;

    [DataField]
    public float HealthMultiplier = 1f;
}
