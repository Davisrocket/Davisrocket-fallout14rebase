// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Projectiles;
using Content.Shared.Temperature;
using Content.Server.Temperature.Components;
using Content.Server.Temperature.Systems;
using Content.Shared.Temperature.Components; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Abilities;

[RegisterComponent]
public sealed partial class TemperatureProjectileComponent : Component
{
    [DataField(required: true)]
    public float Heat;
}

public sealed partial class TemperatureProjectileSystem : EntitySystem
{
    [Dependency] private TemperatureSystem _temperature = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TemperatureProjectileComponent, ProjectileHitEvent>(OnHit);
    }

    private void OnHit(Entity<TemperatureProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        if (TryComp<TemperatureComponent>(args.Target, out var temperature))
            _temperature.ChangeHeat((args.Target, temperature), ent.Comp.Heat); // #Cythisiax Edited - Wizden signature
    }
}
