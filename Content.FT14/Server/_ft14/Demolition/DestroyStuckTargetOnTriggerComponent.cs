using Content.Shared.Trigger.Systems;

namespace Content.Server._ft14.Demolition;

/// <summary>
/// Makes a triggered sticky explosive destroy the specific destructible structure
/// it was planted on. Structures without a destruction threshold remain immune.
/// </summary>
[RegisterComponent]
public sealed partial class DestroyStuckTargetOnTriggerComponent : Component
{
    /// <summary>
    /// Thresholds at or above this value are treated as mapper-authored pseudo-indestructibility.
    /// The Nuclear 14 exterior blast door, for example, deliberately uses 10,000 damage.
    /// </summary>
    [DataField]
    public float MaximumDestructibleThreshold = 5000f;

    // #Cythisiax Added - Wizden triggers carry keys. A C4 starts its timer on "trigger" and explodes on "timer", so C4
    // must set keysIn: [ timer ] here; a signal-fired charge (Hawkins) uses the default "trigger".
    /// <summary>The trigger keys that destroy the target (match the ExplodeOnTrigger keysIn).</summary>
    [DataField]
    public HashSet<string> KeysIn = new() { TriggerSystem.DefaultTriggerKey };
}
