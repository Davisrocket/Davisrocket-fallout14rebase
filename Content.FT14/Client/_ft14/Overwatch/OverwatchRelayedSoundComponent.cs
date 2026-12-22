// #Cythisiax Added - ported from fork Content.Client/_Misfits/Overwatch/OverwatchRelayedSoundComponent.cs
namespace Content.Client._ft14.Overwatch;

[RegisterComponent]
[Access(typeof(OverwatchConsoleSystem))]
public sealed partial class OverwatchRelayedSoundComponent : Component
{
    [DataField]
    public EntityUid? Relay;
}
