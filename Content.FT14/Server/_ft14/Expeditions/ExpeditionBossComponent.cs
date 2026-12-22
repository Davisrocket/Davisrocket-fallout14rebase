using System;
using System.Collections.Generic;
using System.Numerics;
using Content.Shared._ft14.Expeditions;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.Server._ft14.Expeditions;

/// <summary>
/// Server-authoritative state for a generated expedition guardian. The component is
/// intentionally attached only to runtime expedition mobs, never to reusable
/// NPC prototypes or player creatures.
/// </summary>
[RegisterComponent]
public sealed partial class ExpeditionBossComponent : Component
{
    /// <summary>Immutable name generated for this boss instance.</summary>
    public string DisplayName = string.Empty;

    /// <summary>Entity table resolved at death, not at map generation.</summary>
    public string RewardTable = "M14ExpeditionBossReward";

    /// <summary>Stable table seed stored with the boss rather than rerolled on death.</summary>
    public int RewardSeed;

    /// <summary>Prevents duplicate rewards from repeated death/cleanup events.</summary>
    public bool RewardClaimed;

    /// <summary>True for the single planned objective guardian rather than a deep-room elite.</summary>
    public bool IsFinalGuardian;

    /// <summary>Health floor applied when this runtime promotion was configured.</summary>
    public int HealthFloor;

    /// <summary>Whether this boss receives the conservative regeneration modifier.</summary>
    public bool Regenerative;

    /// <summary>Next server time at which the regeneration modifier may heal.</summary>
    public TimeSpan NextRegen;

    // #Cythisiax Added - everything below is runtime state for the scripted boss fight, empty profile means no fight

    // which expeditionBoss prototype drives this boss, empty means the old plain behaviour
    public string ProfileId = string.Empty;

    // arena box on the boss map
    public MapId ArenaMap;
    public Vector2 ArenaCenterWorld;
    public float ArenaHalfWidth;
    public float ArenaHalfHeight;
    public EntityCoordinates ArenaCenter;

    public List<EntityCoordinates> EntranceTiles = new();
    public List<EntityCoordinates> AddSpawnPoints = new();
    public EntityUid? Strongbox;
    public EntityCoordinates? ExitSpot;

    // fight state
    public bool Engaged;
    public bool Sealed;
    public bool Released;
    public bool Enraged;
    public int PhaseIndex;
    public TimeSpan SealAt;
    public TimeSpan LastPlayerInside;

    // spawned things the boss owns
    public List<EntityUid> Barriers = new();
    public List<EntityUid> Adds = new();
    public List<EntityUid> Hazards = new();

    // attack timing
    public Dictionary<string, TimeSpan> NextReady = new();
    public TimeSpan NextAttackAfter;
    public string? PendingAttackId;
    public TimeSpan PendingFireAt;
    public TimeSpan PendingWarnAt;
    public bool PendingWarned;
    public List<EntityCoordinates> PendingSpots = new();
    public int SummonCursor;

    // vulnerable window
    public float VulnerableMultiplier = 1.5f;
    public bool Flaring;
    public bool VulnerableOpen;
    public TimeSpan VulnerableUntil;

    // light and speed baselines so flares and phase speed can be put back
    public bool HasBaseLight;
    public Color BaseLightColor;
    public float BaseLightRadius;
    public float BaseLightEnergy;
    public bool HasBaseSpeed;
    public float BaseWalkSpeed;
    public float BaseSprintSpeed;
    public float BaseAcceleration;
}
