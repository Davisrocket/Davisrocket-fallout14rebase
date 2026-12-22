using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.Explosion;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Vehicles;

/// <summary>
/// A land vehicle that burns fuel while ridden, and catches fire then explodes once it is wrecked.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MotorbikeComponent : Component
{
    [DataField]
    public string FuelSolution = "motorbikeFuel";

    [DataField]
    public ProtoId<ReagentPrototype> FuelReagent = "WeldingFuel";

    [DataField]
    public float FuelUsePerSecond = 0.13f;

    /// <summary>
    /// Most fuel one refill moves.
    /// </summary>
    [DataField]
    public FixedPoint2 RefillAmount = 200;

    [DataField]
    public TimeSpan RefillDelay = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier RefillSound = new SoundPathSpecifier("/Audio/Effects/refill.ogg");

    /// <summary>
    /// Damage at which the bike catches fire.
    /// </summary>
    [DataField]
    public FixedPoint2 MaxIntegrity = 280;

    /// <summary>
    /// Time from catching fire to exploding.
    /// </summary>
    [DataField]
    public TimeSpan ExplosionDelay = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier FuseSound = new SoundPathSpecifier("/Audio/_ft14/Weapons/Effects/Wpn_dynam_fuse.ogg");

    [DataField]
    public ProtoId<ExplosionPrototype> ExplosionType = "Default";

    [DataField]
    public float ExplosionTotalIntensity = 10f;

    [DataField]
    public float ExplosionSlope = 10f;

    [DataField]
    public float ExplosionMaxTileIntensity = 5f;

    /// <summary>
    /// Fuel used but not yet taken from the tank, so tiny per-tick amounts aren't rounded away.
    /// </summary>
    [ViewVariables]
    public float FuelAccumulator;

    [ViewVariables]
    public DoAfterId? RefuelDoAfter;

    [DataField, AutoNetworkedField]
    public bool HasFuel;

    [ViewVariables, AutoNetworkedField]
    public bool Burning;

    [ViewVariables]
    public TimeSpan ExplodeAt;
}

[Serializable, NetSerializable]
public sealed partial class MotorbikeRefuelDoAfterEvent : SimpleDoAfterEvent;
