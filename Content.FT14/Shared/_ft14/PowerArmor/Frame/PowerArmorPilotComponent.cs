// #Cythisiax Added - Marks a mob piloting a power armour frame, so the pilot keeps using their own hands. See PowerArmorFrameSystem.Pilot.cs.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Added to the pilot while they are inside a <see cref="PowerArmorFrameComponent"/>. Unlike a Wizden mech pilot,
/// a power armour pilot picks things up, uses items and shoots with their own hands.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PowerArmorPilotComponent : Component
{
    /// <summary>The frame this mob is piloting.</summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Frame;
}
