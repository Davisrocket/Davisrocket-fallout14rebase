using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Server.Lathe;

public sealed partial class LatheSystem
{
    [Dependency] private SharedGunSystem _gun = default!;
}
