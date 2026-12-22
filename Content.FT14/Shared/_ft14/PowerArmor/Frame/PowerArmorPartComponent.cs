// #Cythisiax Added - Modular power armour frame: one fitted piece (helmet, torso, arm or leg).
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// The six places a part can be fitted on a power armour frame.
/// </summary>
[Serializable, NetSerializable]
public enum PowerArmorPartSlot : byte
{
    Helmet,
    Torso,
    LeftArm,
    RightArm,
    LeftLeg,
    RightLeg,
}

/// <summary>
/// A power armour piece. It is an item while loose and sits in one of the frame's part containers once fitted.
/// It has its own health (its own Damageable); at zero integrity it is broken and stops protecting its slot.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PowerArmorPartComponent : Component
{
    /// <summary>Which frame slot this part fits.</summary>
    [DataField(required: true), AutoNetworkedField]
    public PowerArmorPartSlot Slot;

    /// <summary>Health of this part. Integrity is this minus the damage on the part's own Damageable.</summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 MaxIntegrity = 100;

    /// <summary>Coefficients applied to a hit that lands on this part while it is intact.</summary>
    [DataField]
    public DamageModifierSet? Modifiers;

    /// <summary>Multiplied into the frame's walk and sprint speed while fitted and intact.</summary>
    [DataField, AutoNetworkedField]
    public float SpeedMultiplier = 1f;

    /// <summary>If any fitted part needs it, entering the frame needs power armour training.</summary>
    [DataField, AutoNetworkedField]
    public bool RequiresProficiency = true;

    /// <summary>RSI drawn on the frame while this part is fitted.</summary>
    [DataField, AutoNetworkedField]
    public ResPath? WornRsi;

    /// <summary>State in <see cref="WornRsi"/> drawn on the frame (4 directions).</summary>
    [DataField, AutoNetworkedField]
    public string? WornState;

    /// <summary>True when integrity has reached zero. Set by the frame system.</summary>
    [DataField, AutoNetworkedField]
    public bool Broken;

    /// <summary>The frame this part is fitted in, if any. Set by the frame system.</summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Frame;
}
