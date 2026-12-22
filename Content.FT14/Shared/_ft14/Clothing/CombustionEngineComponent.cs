using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Clothing;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)] // #Cythisiax Edited - raise AfterAutoHandleStateEvent so the client refreshes the wearer's speed
public sealed partial class CombustionEngineComponent : Component
{
    [DataField]
    public string FuelSolution = "fuel";

    [DataField]
    public ProtoId<ReagentPrototype> FuelReagent = "WeldingFuel";

    [DataField]
    public FixedPoint2 FuelUsePerSecond = FixedPoint2.New(0.5f);

    [DataField]
    public SoundSpecifier RefillSound = new SoundPathSpecifier("/Audio/Effects/refill.ogg");

    [ViewVariables]
    public float FuelAccumulator;

    [ViewVariables, AutoNetworkedField]
    public bool EngineRunning = false;

    // #Cythisiax Added - Wizden's ClothingSpeedModifierComponent is [Access]-locked to its own system, so the engine
    // carries its own speed numbers and applies them in CombustionEngineSpeedSystem (shared, so the client predicts it).
    /// <summary>Speed multiplier while the engine runs. Compensates for the suit's own slowdown.</summary>
    [DataField]
    public float RunningSpeedModifier = 4.5f;

    /// <summary>Speed multiplier while the engine is off (65% of the running speed boost).</summary>
    [DataField]
    public float IdleSpeedModifier = 3.25f;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class DelayedExplosionOnBreakComponent : Component
{
    [DataField]
    public float Delay = 3f;

    [DataField]
    public bool Triggered;
}

[Serializable, NetSerializable]
public enum CombustionEngineVisualLayers : byte
{
    Body,
}

[Serializable, NetSerializable]
public enum CombustionEngineVisuals : byte
{
    Running,
}