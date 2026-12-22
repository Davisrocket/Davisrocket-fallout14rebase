// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Medical.Targeting;

/// <summary>A body zone that can be aimed at.</summary>
[Serializable, NetSerializable]
public enum F14TargetZone : byte
{
    Head,
    Torso,
    /// <summary>There is no groin organ: hits and status are the torso's.</summary>
    Groin,
    ArmLeft,
    HandLeft,
    ArmRight,
    HandRight,
    LegLeft,
    FootLeft,
    LegRight,
    FootRight,
}

/// <summary>How hurt a zone looks. Same names and values as the fork.</summary>
[Serializable, NetSerializable]
public enum F14LimbIntegrity : byte
{
    Healthy = 0,
    LightlyWounded = 1,
    SomewhatWounded = 2,
    ModeratelyWounded = 3,
    HeavilyWounded = 4,
    CriticallyWounded = 5,
    Severed = 6,
    Dead = 7,
    Disabled = 8,
}

/// <summary>
/// A body that aims at zones and has limbs that can be hurt. Added by the server to every body that can be operated on.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class F14TargetingComponent : Component
{
    /// <summary>Where this entity's attacks and treatments are aimed.</summary>
    [DataField, AutoNetworkedField]
    public F14TargetZone Zone = F14TargetZone.Torso;

    /// <summary>State of this body's own zones.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<F14TargetZone, F14LimbIntegrity> Status = new()
    {
        { F14TargetZone.Head, F14LimbIntegrity.Healthy },
        { F14TargetZone.Torso, F14LimbIntegrity.Healthy },
        { F14TargetZone.Groin, F14LimbIntegrity.Healthy },
        { F14TargetZone.ArmLeft, F14LimbIntegrity.Healthy },
        { F14TargetZone.HandLeft, F14LimbIntegrity.Healthy },
        { F14TargetZone.ArmRight, F14LimbIntegrity.Healthy },
        { F14TargetZone.HandRight, F14LimbIntegrity.Healthy },
        { F14TargetZone.LegLeft, F14LimbIntegrity.Healthy },
        { F14TargetZone.FootLeft, F14LimbIntegrity.Healthy },
        { F14TargetZone.LegRight, F14LimbIntegrity.Healthy },
        { F14TargetZone.FootRight, F14LimbIntegrity.Healthy },
    };

    /// <summary>Server only: hands taken away because the hand or arm stopped working.</summary>
    [DataField]
    public HashSet<string> RemovedHands = new();
}

/// <summary>
/// Damage one limb has taken, on the organ. Added when first hurt. It never changes what the body itself takes.
/// Organ prototypes can declare it to change the limits.
/// </summary>
[RegisterComponent]
public sealed partial class F14LimbDamageComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2> Damage = new();

    /// <summary>
    /// Upper limit of each level from Healthy to CriticallyWounded, null for the usual ones. The limb stops working at
    /// CriticallyWounded and works again at ModeratelyWounded.
    /// </summary>
    [DataField]
    public Dictionary<F14LimbIntegrity, float>? Thresholds;

    /// <summary>Damage at which the next cut, stab, blow or burn takes the limb off.</summary>
    [DataField]
    public float SeverThreshold = 150f;

    /// <summary>Null: everything but the head. The torso never comes off.</summary>
    [DataField]
    public bool? CanSever;
}

/// <summary>This limb is attached but too hurt to work. A leg with this counts as missing.</summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class F14LimbDisabledComponent : Component;

/// <summary>Raised on the body when one of its limbs stops or starts working.</summary>
[ByRefEvent]
public readonly record struct F14LimbDisabledChangedEvent(EntityUid Organ, bool Disabled);

/// <summary>Sent by a client, as a predicted event, to aim at another zone.</summary>
[Serializable, NetSerializable]
public sealed class F14SelectTargetZoneEvent(F14TargetZone zone) : EntityEventArgs
{
    public readonly F14TargetZone Zone = zone;
}
