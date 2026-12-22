// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Radio;
using Content.Server.Temperature.Components;
using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared.Atmos;
using Content.Shared.Temperature;
using Content.Shared.Atmos.Components; // #Cythisiax Added - Wizden namespace
using Content.Shared.Temperature.Components; // #Cythisiax Added - Wizden namespace
using Content.Shared.Atmos.EntitySystems; // #Cythisiax Added - Wizden namespace
using Content.Shared.Radio; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Abilities;

public sealed partial class GeneticsDependencySystem : EntitySystem
{
    [Dependency] private FlammableSystem _flammable = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SpecialLowTempImmunityComponent, ComponentStartup>(OnLowImmunityStartup);
        SubscribeLocalEvent<SpecialLowTempImmunityComponent, ComponentShutdown>(OnLowImmunityShutdown);
        SubscribeLocalEvent<SpecialHighTempImmunityComponent, ComponentStartup>(OnHighImmunityStartup);
        SubscribeLocalEvent<SpecialHighTempImmunityComponent, ComponentShutdown>(OnHighImmunityShutdown);
        SubscribeLocalEvent<FireImmunityComponent, IgnitedEvent>(OnIgnited);
        SubscribeLocalEvent<FireImmunityComponent, ComponentStartup>(OnFireImmunityStartup);
        SubscribeLocalEvent<RadioReceiveAttemptEvent>(OnRadioReceiveAttempt);
    }

    // #Cythisiax Edited - EE clamped CurrentTemperature on every change; Wizden-native is to move the
    // TemperatureDamage thresholds out of reach while the mutation is present.
    private void OnLowImmunityStartup(Entity<SpecialLowTempImmunityComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<TemperatureDamageComponent>(ent, out var damage))
            return;
        ent.Comp.OriginalThreshold ??= damage.ColdDamageThreshold;
        damage.ColdDamageThreshold = 0f;
    }

    private void OnLowImmunityShutdown(Entity<SpecialLowTempImmunityComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.OriginalThreshold is { } original && TryComp<TemperatureDamageComponent>(ent, out var damage))
            damage.ColdDamageThreshold = original;
    }

    private void OnHighImmunityStartup(Entity<SpecialHighTempImmunityComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<TemperatureDamageComponent>(ent, out var damage))
            return;
        ent.Comp.OriginalThreshold ??= damage.HeatDamageThreshold;
        damage.HeatDamageThreshold = float.MaxValue;
    }

    private void OnHighImmunityShutdown(Entity<SpecialHighTempImmunityComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.OriginalThreshold is { } original && TryComp<TemperatureDamageComponent>(ent, out var damage))
            damage.HeatDamageThreshold = original;
    }

    private void OnIgnited(Entity<FireImmunityComponent> ent, ref IgnitedEvent args)
    {
        _flammable.TryExtinguish(ent.Owner); // #Cythisiax Edited - Wizden TryExtinguish
    }

    private void OnFireImmunityStartup(Entity<FireImmunityComponent> ent, ref ComponentStartup args)
    {
        _flammable.TryExtinguish(ent.Owner); // #Cythisiax Edited - Wizden TryExtinguish
    }

    private void OnRadioReceiveAttempt(ref RadioReceiveAttemptEvent args)
    {
        var receiver = args.RadioReceiver;
        if (HasComp<DeafComponent>(receiver) || HasComp<DeafComponent>(Transform(receiver).ParentUid))
            args.Cancelled = true;
    }
}
