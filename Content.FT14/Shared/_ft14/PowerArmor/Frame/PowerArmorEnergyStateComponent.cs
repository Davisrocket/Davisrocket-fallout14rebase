// #Cythisiax Added - Power armour frame: remembers which low charge warning was shown.
namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Runtime state on a frame for the energy system. Added on demand, server side only, never saved.
/// </summary>
[RegisterComponent]
public sealed partial class PowerArmorEnergyStateComponent : Component
{
    /// <summary>0 fine, 1 at or under 25 percent, 2 at or under 10 percent, 3 empty or no core.</summary>
    public int WarnLevel;
}
