// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUPowerRiserComponent.cs @ 6b9050983c; see ATTRIBUTION.md
namespace Content.Shared._ft14.ZLevels.Core.Components;

[RegisterComponent]
public sealed partial class CMUPowerRiserComponent : Component
{
    /// <summary>
    /// True: this unit is a Source (monitors mains/twin). False: this unit is a Sink (supplies grid).
    /// Independent of Offset direction. Use screwdriver to toggle.
    /// </summary>
    [DataField]
    public bool Source;

    [ViewVariables]
    public bool Powered;
}
