// #Misfits Change Add: Internal server-side marker.
// #Cythisiax Edited - now sits on the blocked spear itself: Wizden's throw-hit events cannot be cancelled, so
// SpearBlockSystem.Update() pulls the spear back out of the mob on the next tick (EE used ThrownItemImmuneComponent).
namespace Content.Shared._ft14.Throwing.Components;

[RegisterComponent]
public sealed partial class SpearBlockCleanupComponent : Component
{
}
