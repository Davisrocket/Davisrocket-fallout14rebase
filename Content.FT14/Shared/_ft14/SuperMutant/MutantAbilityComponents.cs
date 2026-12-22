// #Cythisiax Added - the three mutant abilities from the rebalance doc, WAARGH, 'EADBUTT and GET 'ARD
using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.SuperMutant;

/// <summary>
/// Gives a mutant the three ability buttons and holds all their numbers.
/// </summary>
[RegisterComponent]
public sealed partial class MutantAbilitiesComponent : Component
{
    [DataField]
    public EntProtoId WaarghAction = "ActionMutantWaargh";

    [DataField]
    public EntProtoId HeadbuttAction = "ActionMutantHeadbutt";

    [DataField]
    public EntProtoId BraceAction = "ActionMutantGetArd";

    [DataField]
    public EntityUid? WaarghActionEntity;

    [DataField]
    public EntityUid? HeadbuttActionEntity;

    [DataField]
    public EntityUid? BraceActionEntity;

    /// <summary>
    /// Each use costs this share of a full belly. 0.02 is 2 percent.
    /// </summary>
    [DataField]
    public float ActivationHungerCost = 0.02f;

    // WAARGH

    /// <summary>
    /// Incoming damage gets multiplied by this for each mutant whose roar you are under.
    /// </summary>
    [DataField]
    public float WaarghDamageFactor = 0.9f;

    [DataField]
    public float WaarghRange = 10f; // #Cythisiax Fixed - was 20, past the screen (21x15 tiles, about 10 from the middle)

    [DataField]
    public float WaarghAudibleRange = 12f; // #Cythisiax Fixed - was 25, heard far off screen

    [DataField]
    public TimeSpan WaarghDuration = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier WaarghSound = new SoundCollectionSpecifier("N14SupermutantAttack");

    // 'EADBUTT

    [DataField]
    public float HeadbuttMaxTravel = 3f;

    /// <summary>
    /// Tiles per second while charging.
    /// </summary>
    [DataField]
    public float HeadbuttSpeed = 10f;

    [DataField]
    public TimeSpan HeadbuttWindup = TimeSpan.FromSeconds(0.6);

    /// <summary>
    /// Plain blunt damage before the mutant melee multiplier.
    /// </summary>
    [DataField]
    public float HeadbuttDamage = 8f;

    [DataField]
    public float HeadbuttKnockback = 1f;

    [DataField]
    public float HeadbuttMissSlow = 0.6f;

    [DataField]
    public TimeSpan HeadbuttMissSlowTime = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Someone who just got knocked back can't be knocked back by another headbutt for this long.
    /// </summary>
    [DataField]
    public TimeSpan HeadbuttKnockbackImmunity = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Where the player clicked, kept while the wind up plays.
    /// </summary>
    [ViewVariables]
    public EntityCoordinates? PendingHeadbuttTarget;

    // #Cythisiax Added - set while the WAARGH line is sent, so the speech verb swaps to the mutant shout
    [ViewVariables]
    public bool Shouting;

    // #Cythisiax Added - true while the GET 'ARD wind up plays so a headbutt can't sneak in on top of it
    [ViewVariables]
    public bool BraceWindupActive;

    // GET 'ARD

    [DataField]
    public float BraceDamageFactor = 0.85f;

    [DataField]
    public float BraceWalkFactor = 0.5f;

    [DataField]
    public TimeSpan BraceWindup = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// Holding the stance costs this share of a full belly every upkeep tick.
    /// </summary>
    [DataField]
    public float BraceUpkeepCost = 0.01f;

    [DataField]
    public TimeSpan BraceUpkeepInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The roar and the stance together never cut damage by more than this. 0.70 means at most 30 percent off.
    /// </summary>
    [DataField]
    public float MinimumDamageFactor = 0.70f;
}

/// <summary>
/// On anyone under one or more mutant roars. Each roaring mutant counts once and runs out on its own.
/// </summary>
[RegisterComponent]
public sealed partial class MutantWaarghBuffComponent : Component
{
    /// <summary>
    /// Which mutant roared, and when their part runs out.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> Contributions = new();

    [ViewVariables]
    public float DamageFactor = 0.9f;
}

/// <summary>
/// On a mutant holding the GET 'ARD stance. Networked so the slow walk feels right on the player's own screen.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MutantBraceComponent : Component
{
    [DataField, AutoNetworkedField]
    public float WalkFactor = 0.5f;

    [DataField, AutoNetworkedField]
    public float DamageFactor = 0.85f;

    [ViewVariables]
    public TimeSpan NextUpkeep;
}

/// <summary>
/// On a mutant mid charge.
/// </summary>
[RegisterComponent]
public sealed partial class MutantChargingComponent : Component
{
    [ViewVariables]
    public Vector2 Direction;

    [ViewVariables]
    public TimeSpan EndTime;
}

/// <summary>
/// On someone who just got headbutted back, so a pack of mutants can't juggle them.
/// </summary>
[RegisterComponent]
public sealed partial class MutantHeadbuttImmuneComponent : Component
{
    [ViewVariables]
    public TimeSpan EndTime;
}

public sealed partial class MutantWaarghActionEvent : InstantActionEvent;

public sealed partial class MutantHeadbuttActionEvent : WorldTargetActionEvent;

public sealed partial class MutantGetArdActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class MutantHeadbuttDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class MutantGetArdDoAfterEvent : SimpleDoAfterEvent;
