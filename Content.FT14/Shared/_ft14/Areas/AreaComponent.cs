namespace Content.Shared._ft14.Areas;

// #Cythisiax Edited - moved from Content.Server to Content.Shared (the Area prototypes also carry the client-only AreaMarker), Access attribute dropped
/// <summary>An area entity, one per area prototype per grid. Tags on it are read through AreaSystem.HasAreaTag.</summary>
[RegisterComponent]
public sealed partial class AreaComponent : Component
{
}
