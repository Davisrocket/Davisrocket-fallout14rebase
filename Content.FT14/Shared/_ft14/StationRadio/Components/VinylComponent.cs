// #Cythisiax Added - ported from fork Content.Shared/_Goobstation/StationRadio/Components/VinylComponent.cs
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.StationRadio.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class VinylComponent : Component
{
    /// <summary>
    /// What song should be played when the vinyl is played
    /// </summary>
    [DataField] public SoundPathSpecifier? Song;
}
