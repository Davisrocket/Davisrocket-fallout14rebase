using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Radio;

/// <summary>
/// A radio whose frequency can be set by hand. It only talks to radios on the same frequency.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HandheldRadioTuningComponent : Component
{
    /// <summary>
    /// The frequency it is tuned to. Until someone changes it, it uses its channel's own frequency.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int? Frequency;

    [DataField]
    public int MinFrequency = 1000;

    [DataField]
    public int MaxFrequency = 3000;
}
