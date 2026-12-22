// #Cythisiax Added - losing an organ on Wizden nubody, reworked from the fork's Shitmed HeartSystem, DelayedDeath,
// DebrainedSystem and EyesSystem. AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
namespace Content.Server._ft14.Medical.OrganLoss;

/// <summary>Body that has lost its heart or brain and dies once the timer runs out.</summary>
[RegisterComponent]
public sealed partial class F14DelayedDeathComponent : Component
{
    /// <summary>Seconds from the loss until death.</summary>
    [DataField]
    public float DeathTime = 60f;

    [DataField]
    public float DeathTimer;

    [DataField]
    public bool HeartLost;

    [DataField]
    public bool BrainLost;
}

/// <summary>Body whose eyes were taken out.</summary>
[RegisterComponent]
public sealed partial class F14EyelessComponent : Component;

/// <summary>On an eyes organ: the eye damage its body had when it went in, given back to the body when it comes out.</summary>
[RegisterComponent]
public sealed partial class F14EyeSightComponent : Component
{
    [DataField]
    public int EyeDamage;

    [DataField]
    public int MinDamage;
}
