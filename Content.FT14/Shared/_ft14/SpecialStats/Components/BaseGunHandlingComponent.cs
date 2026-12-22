// #Cythisiax Added - ported from fork: per-mob base multipliers on gun spread and recoil (pets, centaurs, mirelurks)
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.SpecialStats.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class BaseGunHandlingComponent : Component
{
    [DataField]
    public float ClampMin = 0f;
    [DataField]
    public float ClampMax = 180f;

    [DataField]
    public float MinAngleMod = 1f;
    [DataField]
    public float MinAngleAdd = 0f;

    [DataField]
    public float MaxAngleMod = 1f;
    [DataField]
    public float MaxAngleAdd = 0f;

    [DataField]
    public float AngleIncreaseMod = 1f;
    [DataField]
    public float AngleIncreaseAdd = 0f;
}
