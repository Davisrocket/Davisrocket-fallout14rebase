namespace Content.Shared._ft14.StepTrigger;

/// <summary>
/// Lets a step trigger fire for whoever walks over it. Wizden's step trigger only fires when some system
/// allows the attempt, and a plain TriggerOnStepTrigger does not.
/// </summary>
[RegisterComponent]
public sealed partial class F14AlwaysStepTriggerComponent : Component;
