// #Cythisiax Added - Modular power armour frame, built on Wizden's Mech.
using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// A power armour frame. The entity is also a Wizden Mech (vehicle): you climb in and out through
/// ContainerVehicle, and the fusion core sits in the Mech's power cell slot.
/// Six part containers hold the fitted pieces; parts are fitted and removed only while docked at a station.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PowerArmorFrameComponent : Component
{
    public const string HelmetContainer = "pa-part-helmet";
    public const string TorsoContainer = "pa-part-torso";
    public const string LeftArmContainer = "pa-part-arm-left";
    public const string RightArmContainer = "pa-part-arm-right";
    public const string LeftLegContainer = "pa-part-leg-left";
    public const string RightLegContainer = "pa-part-leg-right";

    /// <summary>The Wizden mech battery slot holds the fusion core.</summary>
    public const string CoreSlot = "mech-battery-slot";

    public static readonly PowerArmorPartSlot[] AllSlots =
    {
        PowerArmorPartSlot.Helmet,
        PowerArmorPartSlot.Torso,
        PowerArmorPartSlot.LeftArm,
        PowerArmorPartSlot.RightArm,
        PowerArmorPartSlot.LeftLeg,
        PowerArmorPartSlot.RightLeg,
    };

    /// <summary>Container id for a part slot.</summary>
    public static string ContainerId(PowerArmorPartSlot slot)
    {
        return slot switch
        {
            PowerArmorPartSlot.Helmet => HelmetContainer,
            PowerArmorPartSlot.Torso => TorsoContainer,
            PowerArmorPartSlot.LeftArm => LeftArmContainer,
            PowerArmorPartSlot.RightArm => RightArmContainer,
            PowerArmorPartSlot.LeftLeg => LeftLegContainer,
            PowerArmorPartSlot.RightLeg => RightLegContainer,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
        };
    }

    /// <summary>Entering needs power armour training. Fitted parts can also require it.</summary>
    [DataField, AutoNetworkedField]
    public bool RequiresProficiency = true;

    /// <summary>Salvaged frames: no fusion core is fitted or needed, and they are always powered.</summary>
    [DataField, AutoNetworkedField]
    public bool Coreless;

    /// <summary>Highest walk and sprint multiplier of a coreless frame, whatever parts it wears. Below every cored set.</summary>
    [DataField, AutoNetworkedField]
    public float CorelessSpeedMultiplier = 0.72f;

    /// <summary>Walk and sprint multiplier with no core or an empty core. The frame barely moves.</summary>
    [DataField, AutoNetworkedField]
    public float UnpoweredSpeedMultiplier = 0.15f;

    /// <summary>Coefficients for a hit that lands on a missing or broken part.</summary>
    [DataField]
    public DamageModifierSet? BareModifiers;

    /// <summary>Share of post-coefficient damage that reaches the pilot when an intact part takes the hit.</summary>
    [DataField]
    public float PilotBleedthrough = 0.10f;

    /// <summary>Share of post-coefficient damage that reaches the pilot when the hit lands on a missing or broken part.</summary>
    [DataField]
    public float BrokenBleedthrough = 1.0f;

    /// <summary>Relative chance each slot is the one hit.</summary>
    [DataField]
    public Dictionary<PowerArmorPartSlot, float> HitWeights = new()
    {
        { PowerArmorPartSlot.Torso, 0.35f },
        { PowerArmorPartSlot.LeftLeg, 0.15f },
        { PowerArmorPartSlot.RightLeg, 0.15f },
        { PowerArmorPartSlot.LeftArm, 0.125f },
        { PowerArmorPartSlot.RightArm, 0.125f },
        { PowerArmorPartSlot.Helmet, 0.10f },
    };

    /// <summary>Speed multiplier applied once per broken leg. A missing leg costs nothing.</summary>
    [DataField, AutoNetworkedField]
    public float BrokenLegSpeedMultiplier = 0.75f;

    /// <summary>Seconds to fit a part at a station.</summary>
    [DataField]
    public float FitDelay = 3f;

    /// <summary>Seconds to remove a part at a station, or the helmet anywhere.</summary>
    [DataField]
    public float RemoveDelay = 3f;

    /// <summary>Seconds to dock at or undock from a station.</summary>
    [DataField]
    public float DockDelay = 2f;

    /// <summary>Core drain in watts while someone is inside. A full 5000 J core lasts about 3.5 hours with everything on.</summary>
    [DataField, AutoNetworkedField]
    public float BaseDrawRate = 0.36f;

    /// <summary>Extra drain in watts while the helmet light is on.</summary>
    [DataField, AutoNetworkedField]
    public float LightDrawRate = 0.02f;

    /// <summary>Extra drain in watts while climate control is on.</summary>
    [DataField, AutoNetworkedField]
    public float ClimateDrawRate = 0.02f;

    /// <summary>The station this frame is docked at. Set by the frame system.</summary>
    [DataField, AutoNetworkedField]
    public EntityUid? DockedStation;

    /// <summary>Core present and charged. Set by the energy system.</summary>
    [DataField, AutoNetworkedField]
    public bool Powered;

    /// <summary>Helmet light on. Set by the energy and helmet systems.</summary>
    [DataField, AutoNetworkedField]
    public bool LightOn;

    /// <summary>Climate control on. Set by the climate system.</summary>
    [DataField, AutoNetworkedField]
    public bool ClimateOn;
}
