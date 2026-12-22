// #Cythisiax Added - ported from fork Content.Shared/_Goobstation/StationRadio/Components/StationRadioReceiverComponent.cs
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.StationRadio.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StationRadioReceiverComponent : Component
{
    /// <summary>
    /// The sound entity being played
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? SoundEntity;

    /// <summary>
    /// Is the radio turned on
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Active = true;

    /// <summary>
    /// Default audio params for the played audio.
    /// </summary>
    [DataField, AutoNetworkedField]
    public AudioParams DefaultParams = AudioParams.Default.WithVolume(-5f).WithMaxDistance(8f); // 8 is just the edge of the screen usually
}
