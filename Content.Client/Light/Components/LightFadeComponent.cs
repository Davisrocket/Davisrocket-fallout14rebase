namespace Content.Client.Light.Components;

/// <summary>
/// Fades out the <see cref="SharedPointLightComponent"/> attached to this entity.
/// </summary>
[RegisterComponent]
public sealed partial class LightFadeComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), DataField("duration")]
    public float Duration = 0.5f;

    // #Cythisiax Added - ported from fork: duration of the fade-in ramp before the fade-out starts (0 = no ramp, matches Wizden behaviour).
    [ViewVariables(VVAccess.ReadWrite), DataField]
    public float RampUpDuration = 0f;
}
