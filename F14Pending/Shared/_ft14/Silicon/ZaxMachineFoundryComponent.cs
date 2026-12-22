// #Cythisiax Added - split out of the fork's ZaxUnitComponent.cs. ZaxUnit, ZaxLinkedUnit and ZaxCore are live in
// Content.FT14/Shared/_ft14/Silicon/ZaxUnitComponent.cs; this marker stays pending with the foundry machine
// (F14Pending/.../Machines/zax_machine_foundry.yml) and ZaxPopulationSystem, see done-16b.md.
namespace Content.Shared._ft14.Silicon;

/// <summary>
/// [Changed by MisfitsCrew/Operator] Marks the Z.A.X machine foundry whose unit recipes are governed by the global
/// active-unit and C-27 limits.
/// </summary>
[RegisterComponent]
public sealed partial class ZaxMachineFoundryComponent : Component
{
    [DataField]
    public int MaxActiveUnits = 10;

    [DataField]
    public int MaxActiveC27s = 1;
}
