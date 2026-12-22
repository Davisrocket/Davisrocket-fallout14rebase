// #Cythisiax Added - ported from fork Content.Server/_Misfits/VaultDoorConsole/VaultDoorPendingBoltComponent.cs
namespace Content.Server._ft14.VaultDoorConsole;

[RegisterComponent, Access(typeof(VaultDoorConsoleSystem))]
public sealed partial class VaultDoorPendingBoltComponent : Component
{
    public EntityUid Console;
}
