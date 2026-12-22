// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Silicon/ZaxUnitComponent.cs (ZaxUnit, ZaxLinkedUnit and ZaxCore markers)
namespace Content.Shared._ft14.Silicon;

/// <summary>
/// Marks NPC silicon units that may receive Station AI field commands.
/// </summary>
[RegisterComponent]
public sealed partial class ZaxUnitComponent : Component;

/// <summary>
/// Marks any Z.A.X-linked chassis that should appear in the Z.A.X Core linked-unit directory.
/// </summary>
[RegisterComponent]
public sealed partial class ZaxLinkedUnitComponent : Component;

// #Cythisiax Added - ZaxCore from the fork's ZaxUnitComponent.cs (the foundry marker stays in F14Pending with the foundry)
/// <summary>
/// Identifies the physical Z.A.X core. This prevents Station AI cores which share
/// AiHeld from gaining access to Z.A.X-only consciousness shunting.
/// </summary>
[RegisterComponent]
public sealed partial class ZaxCoreComponent : Component;
