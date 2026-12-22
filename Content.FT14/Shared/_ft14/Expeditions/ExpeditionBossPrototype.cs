// #Cythisiax Added - plain data for a scripted expedition boss fight, read by the server boss system
using Content.Shared.EntityTable;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Expeditions;

// #Cythisiax Added - the three kinds of telegraphed attack a boss can use
public enum ExpeditionBossAttackKind
{
    RadBurst,
    Summon,
    GroundHazard,
}

// #Cythisiax Added - one boss fight profile, looked up by id when the generator sets a boss up
[Prototype] // #Cythisiax Edited - id matches the class name, so no argument (RA0042)
public sealed partial class ExpeditionBossPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public ExpeditionMobFamily Family { get; private set; } = ExpeditionMobFamily.Wildlife;

    // entity the generator spawns as the boss, optional
    [DataField]
    public EntProtoId? Mob { get; private set; }

    // damage taken multiplier while a vulnerable window is open
    [DataField]
    public float VulnerableMultiplier { get; private set; } = 1.5f;

    // cooldowns are multiplied by this once the boss is enraged
    [DataField]
    public float EnrageCooldownScale { get; private set; } = 0.6f;

    // entity table rolled into the strongbox when the boss dies, optional
    [DataField]
    public ProtoId<EntityTablePrototype>? StrongboxTable { get; private set; }

    // entity dropped at the corpse, optional
    [DataField]
    public EntProtoId? Trophy { get; private set; }

    [DataField]
    public List<ExpeditionBossAttackEntry> Attacks { get; private set; } = new();

    // phases are listed from first to last
    [DataField]
    public List<ExpeditionBossPhaseEntry> Phases { get; private set; } = new();
}

// #Cythisiax Added - one attack the boss can use
[DataDefinition]
public sealed partial class ExpeditionBossAttackEntry
{
    [DataField(required: true)]
    public string Id { get; private set; } = string.Empty;

    [DataField]
    public ExpeditionBossAttackKind Kind { get; private set; } = ExpeditionBossAttackKind.RadBurst;

    // seconds before this attack can be used again
    [DataField]
    public float Cooldown { get; private set; } = 15f;

    // seconds between the warning and the hit
    [DataField]
    public float Windup { get; private set; } = 2f;

    // locale key shown when the windup starts, optional
    [DataField]
    public string? Popup { get; private set; }

    // entity to spawn, what it means depends on the kind
    [DataField]
    public EntProtoId? Spawn { get; private set; }

    [DataField]
    public int Count { get; private set; } = 1;

    // seconds the boss takes extra damage after the attack fires
    [DataField]
    public float VulnerableSeconds { get; private set; }

    // total damage healed on the boss and its allies when a summon lands
    [DataField]
    public float Heal { get; private set; }

    [DataField]
    public float HealRadius { get; private set; }
}

// #Cythisiax Added - one phase of the fight
[DataDefinition]
public sealed partial class ExpeditionBossPhaseEntry
{
    // the phase lasts while the boss health fraction is above this value, then the next one starts
    [DataField]
    public float HealthAbove { get; private set; }

    // attack ids usable in this phase
    [DataField]
    public List<string> Attacks { get; private set; } = new();

    [DataField]
    public float CooldownScale { get; private set; } = 1f;

    [DataField]
    public float SpeedScale { get; private set; } = 1f;

    // locale key shown on entering the phase, optional
    [DataField]
    public string? Popup { get; private set; }
}
