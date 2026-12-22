// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUZLevelShooterComponent.cs @ 6b9050983c; see ATTRIBUTION.md
using Content.Shared._ft14.ZLevels.Core.EntitySystems;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ZLevels.Core.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true), UnsavedComponent] // #Cythisiax Edited - Access(typeof(CMUZLevelShootingSystem)) dropped, the shooting system is not ported
public sealed partial class CMUZLevelShooterComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool ShootDown;

    // cursor is over the level below through a hole. client syncs it, separate from ShootDown
    // so it can't clobber the blackfoot door gun's manual mode
    [DataField, AutoNetworkedField]
    public bool AimDown;
}
