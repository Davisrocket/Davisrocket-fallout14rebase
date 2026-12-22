// #Cythisiax Added - lets the server robot picker tell the shared spawn code which body to make
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.RobotSlots;

/// <summary>
/// Raised broadcast by StationSpawningSystem right before it spawns a player mob.
/// When handled, <see cref="Entity"/> is the mob to spawn, or null to make the species body from the profile
/// even on a job that normally spawns one fixed mob.
/// </summary>
[ByRefEvent]
public record struct RobotBodyOverrideEvent
{
    public bool Handled;
    public EntProtoId? Entity;
}
